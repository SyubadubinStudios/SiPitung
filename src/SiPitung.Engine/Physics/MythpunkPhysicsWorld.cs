using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.CollisionDetection;
using BepuPhysics.Constraints;
using BepuUtilities;
using BepuUtilities.Memory;

namespace SiPitung.Engine.Physics;

public readonly record struct ArenaBoxObstacle(Vector3 Center, Vector3 HalfExtents, int MaterialKind);

public struct GibFragment
{
    public Vector3 Position;
    public Vector3 Velocity;
    public Vector3 AngularVelocity;
    public Vector3 Rotation;
    public Vector3 ColorRgb;
    public float Scale;
    public float Lifetime;
    public bool Active;
}

/// <summary>
/// Zero-allocation 2D Spatial Hash Grid for O(1) broadphase queries of enemies, projectiles, and splash damage.
/// </summary>
public sealed class SpatialGrid2D
{
    private const int GridDim = 32;
    private const int MaxPerCell = 24;
    private readonly float _cellSize;
    private readonly float _halfWorld;
    private readonly int[] _counts = new int[GridDim * GridDim];
    private readonly int[] _entries = new int[GridDim * GridDim * MaxPerCell];

    public SpatialGrid2D(float worldSize = 128f)
    {
        _halfWorld = worldSize * 0.5f;
        _cellSize = worldSize / GridDim;
    }

    public void Clear() => Array.Clear(_counts, 0, _counts.Length);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private (int cx, int cz) ToCell(Vector3 pos)
    {
        int cx = Math.Clamp((int)((pos.X + _halfWorld) / _cellSize), 0, GridDim - 1);
        int cz = Math.Clamp((int)((pos.Z + _halfWorld) / _cellSize), 0, GridDim - 1);
        return (cx, cz);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Insert(int entityIndex, Vector3 pos)
    {
        var (cx, cz) = ToCell(pos);
        int cell = cz * GridDim + cx;
        int c = _counts[cell];
        if (c < MaxPerCell)
        {
            _entries[cell * MaxPerCell + c] = entityIndex;
            _counts[cell] = c + 1;
        }
    }

    public int QueryRadius(Vector3 center, float radius, Span<int> results)
    {
        int found = 0;
        var (minX, minZ) = ToCell(center - new Vector3(radius, 0, radius));
        var (maxX, maxZ) = ToCell(center + new Vector3(radius, 0, radius));
        for (int cz = minZ; cz <= maxZ; cz++)
        {
            for (int cx = minX; cx <= maxX; cx++)
            {
                int cell = cz * GridDim + cx;
                int count = _counts[cell];
                int baseIdx = cell * MaxPerCell;
                for (int i = 0; i < count; i++)
                {
                    if (found >= results.Length)
                        return found;
                    results[found++] = _entries[baseIdx + i];
                }
            }
        }
        return found;
    }
}

public struct DynamicDebrisVisual
{
    public Vector3 Position;
    public Quaternion Orientation;
    public Vector3 HalfExtents;
    public Vector3 ColorRgb;
}

/// <summary>
/// Integrates BepuPhysics v2 static + dynamic rigid-body simulation with a dedicated high-speed
/// Swept FPS Silat Character Controller and Ragdoll/Gib impulse solver.
/// </summary>
public sealed class MythpunkPhysicsWorld : IDisposable
{
    private readonly BufferPool _bufferPool;
    private readonly Simulation _simulation;
    private readonly List<ArenaBoxObstacle> _obstacles = new(128);
    private readonly List<(BodyHandle Handle, Vector3 HalfExtents, Vector3 ColorRgb)> _dynamicBodies = new(32);
    private readonly GibFragment[] _gibs = new GibFragment[256];
    private int _gibCursor;
    public float ArenaHalfExtent { get; private set; } = 46f;
    public const float MaxArenaCeilingY = 14.5f;

    private struct SimpleNarrowPhaseCallbacks : INarrowPhaseCallbacks
    {
        public void Initialize(Simulation simulation) { }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidableReference a, CollidableReference b, ref float speculativeMargin) => true;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool AllowContactGeneration(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB) => true;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold<TManifold>(int workerIndex, CollidablePair pair, ref TManifold manifold, out PairMaterialProperties pairMaterial)
            where TManifold : unmanaged, IContactManifold<TManifold>
        {
            pairMaterial.FrictionCoefficient = 0.8f;
            pairMaterial.MaximumRecoveryVelocity = 2.0f;
            pairMaterial.SpringSettings = new SpringSettings(30f, 1f);
            return true;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool ConfigureContactManifold(int workerIndex, CollidablePair pair, int childIndexA, int childIndexB, ref ConvexContactManifold manifold) => true;
        public void Dispose() { }
    }

    private struct SimplePoseIntegratorCallbacks : IPoseIntegratorCallbacks
    {
        public readonly AngularIntegrationMode AngularIntegrationMode => AngularIntegrationMode.Nonconserving;
        public readonly bool AllowSubstepsForUnconstrainedBodies => false;
        public readonly bool IntegrateVelocityForKinematics => false;
        public void Initialize(Simulation simulation) { }
        public void PrepareForIntegration(float dt) { }
        public void IntegrateVelocity(Vector<int> bodyIndices, Vector3Wide position, QuaternionWide orientation, BodyInertiaWide localInertia, Vector<int> integrationMask, int workerIndex, Vector<float> dt, ref BodyVelocityWide velocity)
        {
            velocity.Linear.Y -= new Vector<float>(22.0f) * dt;
        }
    }

    public MythpunkPhysicsWorld()
    {
        _bufferPool = new BufferPool();
        _simulation = Simulation.Create(
            _bufferPool,
            new SimpleNarrowPhaseCallbacks(),
            new SimplePoseIntegratorCallbacks(),
            new SolveDescription(4, 1));
    }

    public IReadOnlyList<ArenaBoxObstacle> Obstacles => _obstacles;
    public ReadOnlySpan<GibFragment> Gibs => _gibs;
    public int StaticCount => _simulation.Statics.Count;
    public int DynamicBodyCount => _dynamicBodies.Count;

    public void RebuildArenaGeometry(float arenaHalfExtent, ReadOnlySpan<ArenaBoxObstacle> obstacles)
    {
        ArenaHalfExtent = arenaHalfExtent;
        _obstacles.Clear();
        _dynamicBodies.Clear();
        _simulation.Clear();

        // Register floor & obstacles in BepuPhysics v2 static set
        var floorShape = _simulation.Shapes.Add(new Box(arenaHalfExtent * 2.2f, 2.0f, arenaHalfExtent * 2.2f));
        _simulation.Statics.Add(new StaticDescription(new Vector3(0f, -1.0f, 0f), floorShape));

        foreach (ref readonly var obs in obstacles)
        {
            _obstacles.Add(obs);
            var box = _simulation.Shapes.Add(new Box(
                MathF.Max(0.2f, obs.HalfExtents.X * 2f),
                MathF.Max(0.2f, obs.HalfExtents.Y * 2f),
                MathF.Max(0.2f, obs.HalfExtents.Z * 2f)));
            _simulation.Statics.Add(new StaticDescription(obs.Center, box));
        }

        // Spawn 12 interactive BepuPhysics v2 dynamic rigid-body Pusaka Candi Relics / Supply Crates!
        ReadOnlySpan<Vector3> cratePositions =
        [
            new(-7.5f, 1.2f, 9f), new(7.5f, 1.2f, 9f),
            new(-7.5f, 1.2f, -9f), new(7.5f, 1.2f, -9f),
            new(-15f, 1.2f, 6f), new(15f, 1.2f, 6f),
            new(-15f, 1.2f, -6f), new(15f, 1.2f, -6f)
        ];
        for (int i = 0; i < cratePositions.Length; i++)
        {
            SpawnDynamicRigidBox(cratePositions[i], new Vector3(0.45f, 0.45f, 0.45f), 8f,
                i % 2 == 0 ? new Vector3(0.88f, 0.66f, 0.24f) : new Vector3(0.16f, 0.86f, 0.80f));
        }

        Array.Clear(_gibs, 0, _gibs.Length);
    }

    public BodyHandle SpawnDynamicRigidBox(Vector3 pos, Vector3 halfExtents, float mass, Vector3 colorRgb)
    {
        var box = new Box(halfExtents.X * 2f, halfExtents.Y * 2f, halfExtents.Z * 2f);
        var inertia = box.ComputeInertia(mass);
        var shapeIndex = _simulation.Shapes.Add(box);
        var handle = _simulation.Bodies.Add(BodyDescription.CreateDynamic(pos, inertia, new CollidableDescription(shapeIndex, 0.1f), 0.01f));
        _dynamicBodies.Add((handle, halfExtents, colorRgb));
        return handle;
    }

    public void ApplyRadialImpulse(Vector3 center, float radius, float strength)
    {
        float rSq = radius * radius;
        for (int i = 0; i < _dynamicBodies.Count; i++)
        {
            var body = _simulation.Bodies.GetBodyReference(_dynamicBodies[i].Handle);
            Vector3 delta = body.Pose.Position - center;
            float dSq = delta.LengthSquared();
            if (dSq > rSq || dSq < 0.001f) continue;
            float d = MathF.Sqrt(dSq);
            float factor = (1f - d / radius) * strength;
            Vector3 impulse = (delta / d + new Vector3(0f, 0.55f, 0f)) * factor;
            body.Awake = true;
            body.ApplyLinearImpulse(impulse);
        }
    }

    public int CopyDynamicBodyVisuals(Span<DynamicDebrisVisual> dest)
    {
        int count = Math.Min(dest.Length, _dynamicBodies.Count);
        for (int i = 0; i < count; i++)
        {
            var (handle, ext, col) = _dynamicBodies[i];
            var body = _simulation.Bodies.GetBodyReference(handle);
            dest[i] = new DynamicDebrisVisual
            {
                Position = body.Pose.Position,
                Orientation = body.Pose.Orientation,
                HalfExtents = ext,
                ColorRgb = col
            };
        }
        return count;
    }

    public void Step(float dt)
    {
        float clampedDt = Math.Clamp(dt, 0.0005f, 0.033f);
        _simulation.Timestep(clampedDt);

        // Update active Ragdoll/Spirit Gibs
        for (int i = 0; i < _gibs.Length; i++)
        {
            ref var g = ref _gibs[i];
            if (!g.Active) continue;
            g.Lifetime -= clampedDt;
            if (g.Lifetime <= 0f)
            {
                g.Active = false;
                continue;
            }
            g.Velocity.Y -= 24f * clampedDt;
            g.Position += g.Velocity * clampedDt;
            g.Rotation += g.AngularVelocity * clampedDt;
            if (g.Position.Y < g.Scale * 0.5f)
            {
                g.Position.Y = g.Scale * 0.5f;
                g.Velocity.Y = -g.Velocity.Y * 0.42f;
                g.Velocity.X *= 0.78f;
                g.Velocity.Z *= 0.78f;
            }
        }
    }

    public void SpawnGibBurst(Vector3 origin, Vector3 accentColor, int count = 12, float force = 14f)
    {
        for (int i = 0; i < count; i++)
        {
            float a = (i / (float)count) * MathF.Tau + (i * 0.618f);
            float elev = 0.35f + (i % 4) * 0.22f;
            Vector3 dir = Vector3.Normalize(new Vector3(MathF.Cos(a), elev, MathF.Sin(a)));
            _gibs[_gibCursor] = new GibFragment
            {
                Position = origin + dir * 0.35f,
                Velocity = dir * (force * (0.65f + (i % 5) * 0.16f)),
                AngularVelocity = new Vector3(a * 3f, -a * 2.4f, 4.5f),
                Rotation = Vector3.Zero,
                ColorRgb = (i % 3 == 0) ? accentColor : new Vector3(0.42f, 0.08f, 0.10f),
                Scale = 0.14f + (i % 3) * 0.07f,
                Lifetime = 1.6f + (i % 4) * 0.35f,
                Active = true
            };
            _gibCursor = (_gibCursor + 1) % _gibs.Length;
        }
    }

    /// <summary>
    /// Swept cylinder-vs-arena obstacle resolution for ultra-responsive DOOM-style Silat movement (sliding smoothly along walls & platforms).
    /// </summary>
    public Vector3 ResolveCharacterMove(Vector3 currentPos, ref Vector3 velocity, float radius, float height, float dt, out bool grounded)
    {
        // Guard against any non-finite vector corruption (NaN/Infinity) so entities can never vanish!
        if (!float.IsFinite(currentPos.X) || !float.IsFinite(currentPos.Y) || !float.IsFinite(currentPos.Z))
            currentPos = new Vector3(0f, 0.2f, -10f);
        if (!float.IsFinite(velocity.X) || !float.IsFinite(velocity.Y) || !float.IsFinite(velocity.Z))
            velocity = Vector3.Zero;

        Vector3 next = currentPos + velocity * dt;
        grounded = false;
        float floorY = 0f;

        // Strictly inside outer perimeter walls (walls sit at ±ArenaHalfExtent with HalfExtent 1.2f -> inner face at ArenaHalfExtent - 1.2f)
        float bound = MathF.Max(4f, ArenaHalfExtent - 1.35f - radius);
        next.X = Math.Clamp(next.X, -bound, bound);
        next.Z = Math.Clamp(next.Z, -bound, bound);

        for (int i = 0; i < _obstacles.Count; i++)
        {
            var obs = _obstacles[i];
            float minX = obs.Center.X - obs.HalfExtents.X - radius;
            float maxX = obs.Center.X + obs.HalfExtents.X + radius;
            float minZ = obs.Center.Z - obs.HalfExtents.Z - radius;
            float maxZ = obs.Center.Z + obs.HalfExtents.Z + radius;
            float topY = obs.Center.Y + obs.HalfExtents.Y;
            float botY = obs.Center.Y - obs.HalfExtents.Y;

            if (next.X > minX && next.X < maxX && next.Z > minZ && next.Z < maxZ)
            {
                // Step up / stand on top of platforms
                if (currentPos.Y >= topY - 0.55f && next.Y <= topY + 0.08f && velocity.Y <= 0.5f)
                {
                    floorY = MathF.Max(floorY, topY);
                    continue;
                }

                if (next.Y < topY && next.Y + height > botY)
                {
                    float penLeft = MathF.Abs(next.X - minX);
                    float penRight = MathF.Abs(maxX - next.X);
                    float penBack = MathF.Abs(next.Z - minZ);
                    float penFront = MathF.Abs(maxZ - next.Z);
                    float minPen = MathF.Min(MathF.Min(penLeft, penRight), MathF.Min(penBack, penFront));

                    if (minPen == penLeft) { next.X = minX; if (velocity.X > 0) velocity.X = 0; }
                    else if (minPen == penRight) { next.X = maxX; if (velocity.X < 0) velocity.X = 0; }
                    else if (minPen == penBack) { next.Z = minZ; if (velocity.Z > 0) velocity.Z = 0; }
                    else { next.Z = maxZ; if (velocity.Z < 0) velocity.Z = 0; }
                }
            }
        }

        // Final strict inner-arena & vertical ceiling clamp so no entity can ever escape outside walls or into the sky!
        next.X = Math.Clamp(next.X, -bound, bound);
        next.Z = Math.Clamp(next.Z, -bound, bound);
        if (next.Y > MaxArenaCeilingY)
        {
            next.Y = MaxArenaCeilingY;
            if (velocity.Y > 0f) velocity.Y = 0f;
        }

        const float groundSnapEpsilon = 0.04f;
        if (next.Y <= floorY + groundSnapEpsilon && velocity.Y <= 0f)
        {
            next.Y = floorY;
            velocity.Y = 0f;
            grounded = true;
        }
        else if (next.Y <= floorY)
        {
            next.Y = floorY;
            grounded = true;
        }

        return next;
    }

    /// <summary>
    /// Guarantees any spawned or teleported character lands strictly inside playable arena bounds and outside solid walls/pillars.
    /// </summary>
    public Vector3 FindSafePosition(Vector3 desired, float radius, float height)
    {
        if (!float.IsFinite(desired.X) || !float.IsFinite(desired.Y) || !float.IsFinite(desired.Z))
            desired = new Vector3(0f, 0.2f, -14f);

        float bound = MathF.Max(4f, ArenaHalfExtent - 2.2f - radius);
        Vector3 candidate = new(
            Math.Clamp(desired.X, -bound, bound),
            Math.Clamp(desired.Y, 0.05f, 6.0f),
            Math.Clamp(desired.Z, -bound, bound));

        // Resolve out of any solid obstacle (pillars/overpasses/walls) iteratively
        for (int iter = 0; iter < 4; iter++)
        {
            bool collided = false;
            for (int i = 0; i < _obstacles.Count; i++)
            {
                var obs = _obstacles[i];
                float minX = obs.Center.X - obs.HalfExtents.X - radius - 0.35f;
                float maxX = obs.Center.X + obs.HalfExtents.X + radius + 0.35f;
                float minZ = obs.Center.Z - obs.HalfExtents.Z - radius - 0.35f;
                float maxZ = obs.Center.Z + obs.HalfExtents.Z + radius + 0.35f;
                float topY = obs.Center.Y + obs.HalfExtents.Y;
                float botY = obs.Center.Y - obs.HalfExtents.Y;

                if (candidate.X > minX && candidate.X < maxX && candidate.Z > minZ && candidate.Z < maxZ && candidate.Y < topY && candidate.Y + height > botY)
                {
                    collided = true;
                    // Low platforms (like central altar/terraces): place cleanly on top!
                    if (topY <= 2.3f)
                    {
                        candidate.Y = topY + 0.05f;
                    }
                    else
                    {
                        // Tall pillar or wall: push toward arena center
                        Vector2 toCenter = new(-candidate.X, -candidate.Z);
                        float len = toCenter.Length();
                        Vector2 push = len > 0.1f ? toCenter / len : new Vector2(0f, 1f);
                        candidate.X = Math.Clamp(candidate.X + push.X * (obs.HalfExtents.X + radius + 1.2f), -bound, bound);
                        candidate.Z = Math.Clamp(candidate.Z + push.Y * (obs.HalfExtents.Z + radius + 1.2f), -bound, bound);
                    }
                }
            }
            if (!collided) break;
        }

        return candidate;
    }

    public bool RayHitsObstacle(Vector3 origin, Vector3 direction, float maxDist, out float hitDist)
    {
        hitDist = maxDist;
        bool hit = false;
        Vector3 invDir = new(
            MathF.Abs(direction.X) > 1e-6f ? 1f / direction.X : 1e6f,
            MathF.Abs(direction.Y) > 1e-6f ? 1f / direction.Y : 1e6f,
            MathF.Abs(direction.Z) > 1e-6f ? 1f / direction.Z : 1e6f);

        for (int i = 0; i < _obstacles.Count; i++)
        {
            var obs = _obstacles[i];
            Vector3 bMin = obs.Center - obs.HalfExtents;
            Vector3 bMax = obs.Center + obs.HalfExtents;

            float t1 = (bMin.X - origin.X) * invDir.X;
            float t2 = (bMax.X - origin.X) * invDir.X;
            float t3 = (bMin.Y - origin.Y) * invDir.Y;
            float t4 = (bMax.Y - origin.Y) * invDir.Y;
            float t5 = (bMin.Z - origin.Z) * invDir.Z;
            float t6 = (bMax.Z - origin.Z) * invDir.Z;

            float tmin = MathF.Max(MathF.Max(MathF.Min(t1, t2), MathF.Min(t3, t4)), MathF.Min(t5, t6));
            float tmax = MathF.Min(MathF.Min(MathF.Max(t1, t2), MathF.Max(t3, t4)), MathF.Max(t5, t6));

            if (tmax >= 0f && tmin <= tmax && tmin >= 0f && tmin < hitDist)
            {
                hitDist = tmin;
                hit = true;
            }
        }
        return hit;
    }

    public void Dispose()
    {
        _simulation.Dispose();
        _bufferPool.Clear();
    }
}
