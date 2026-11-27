using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using SiPitung.Shared;

namespace SiPitung.Engine.Ecs;

public readonly record struct EntityId(int Index, int Generation)
{
    public static readonly EntityId Invalid = new(-1, 0);
    public bool IsValid => Index >= 0;
}

[Flags]
public enum ComponentMask : uint
{
    None = 0,
    Transform = 1 << 0,
    Velocity = 1 << 1,
    Health = 1 << 2,
    Enemy = 1 << 3,
    Boss = 1 << 4,
    Projectile = 1 << 5,
    Pickup = 1 << 6,
    Totem = 1 << 7,
    Companion = 1 << 8
}

public struct TransformComponent
{
    public Vector3 Position;
    public Vector3 Scale;
    public float Yaw;
    public float Pitch;
    public float Radius;
    public float Height;
}

public struct VelocityComponent
{
    public Vector3 Linear;
    public Vector3 Knockback;
    public float Drag;
    public bool Grounded;
    public bool Flying;
}

public struct HealthComponent
{
    public float Current;
    public float Max;
    public float Shield;
    public float MaxShield;
    public float StaggerTimer;
    public float HitFlashTimer;
    public float FreezeTimer;
    public float BurnTimer;
    public bool IsGloryKillable => Current > 0f && (StaggerTimer > 0f || Current <= Max * 0.24f);
    public bool IsCapturable => Current > 0f && Current <= Max * 0.30f;
}

public enum AiActionType : byte
{
    Idle = 0,
    Advance = 1,
    Flank = 2,
    MeleeStrike = 3,
    LeapSlam = 4,
    RangedBarrage = 5,
    PhaseBlink = 6,
    ShieldAllies = 7,
    Staggered = 8
}

public struct EnemyAiComponent
{
    public EnemyKind Kind;
    public BossKind Boss;
    public AiActionType CurrentAction;
    public CharacterAnimClip AnimClip;
    public float ActionTimer;
    public float AttackCooldown;
    public float AttackAnimTimer;
    public float SpecialCooldown;
    public float AnimTime;
    public float StrafeSign;
    public int Phase;
    public bool EnragedByTotem;
    public bool HasAttackToken;
}

public enum ProjectileBehaviour : byte
{
    Standard = 0,
    Explosive = 1,
    Piercing = 2,
    Ricochet = 3,
    SonicWave = 4,
    NagaDragon = 5,
    EnemyFireball = 6
}

public struct ProjectileComponent
{
    public WeaponId SourceWeapon;
    public ProjectileBehaviour Behaviour;
    public float Damage;
    public float Lifetime;
    public float SplashRadius;
    public int BouncesRemaining;
    public int PiercesRemaining;
    public bool FromPlayer;
    public Vector3 ColorRgb;
}

public enum PickupKind : byte
{
    HealthJamu = 0,
    BatikShield = 1,
    AmmoPack = 2,
    SpiritEssence = 3,
    GobogCoin = 4
}

public struct PickupComponent
{
    public PickupKind Kind;
    public float Amount;
    public float BobPhase;
    public EnemyKind SpiritSource;
}

/// <summary>
/// Zero-GC Structure-of-Arrays (SoA) Entity Component System engineered for 60-240+ FPS arena combat.
/// All hot-path iteration operates over contiguous Span&lt;T&gt; buffers with generation-checked handles.
/// </summary>
public sealed class EcsWorld : IDisposable
{
    private readonly int _capacity;
    private readonly ComponentMask[] _masks;
    private readonly int[] _generations;
    private readonly int[] _freeStack;
    private int _freeTop;
    private int _highWaterMark;
    private int _activeCount;

    private readonly TransformComponent[] _transforms;
    private readonly VelocityComponent[] _velocities;
    private readonly HealthComponent[] _healths;
    private readonly EnemyAiComponent[] _enemies;
    private readonly ProjectileComponent[] _projectiles;
    private readonly PickupComponent[] _pickups;

    private readonly int[] _destroyQueue;
    private int _destroyCount;

    public EcsWorld(int capacity = 2048)
    {
        _capacity = capacity;
        _masks = ArrayPool<ComponentMask>.Shared.Rent(capacity);
        _generations = ArrayPool<int>.Shared.Rent(capacity);
        _freeStack = ArrayPool<int>.Shared.Rent(capacity);
        _transforms = ArrayPool<TransformComponent>.Shared.Rent(capacity);
        _velocities = ArrayPool<VelocityComponent>.Shared.Rent(capacity);
        _healths = ArrayPool<HealthComponent>.Shared.Rent(capacity);
        _enemies = ArrayPool<EnemyAiComponent>.Shared.Rent(capacity);
        _projectiles = ArrayPool<ProjectileComponent>.Shared.Rent(capacity);
        _pickups = ArrayPool<PickupComponent>.Shared.Rent(capacity);
        _destroyQueue = ArrayPool<int>.Shared.Rent(capacity);

        Array.Clear(_masks, 0, capacity);
        Array.Fill(_generations, 1, 0, capacity);
    }

    public int Capacity => _capacity;
    public int ActiveCount => _activeCount;
    public int HighWaterMark => _highWaterMark;

    public Span<ComponentMask> Masks => _masks.AsSpan(0, _highWaterMark);
    public Span<TransformComponent> Transforms => _transforms.AsSpan(0, _highWaterMark);
    public Span<VelocityComponent> Velocities => _velocities.AsSpan(0, _highWaterMark);
    public Span<HealthComponent> Healths => _healths.AsSpan(0, _highWaterMark);
    public Span<EnemyAiComponent> Enemies => _enemies.AsSpan(0, _highWaterMark);
    public Span<ProjectileComponent> Projectiles => _projectiles.AsSpan(0, _highWaterMark);
    public Span<PickupComponent> Pickups => _pickups.AsSpan(0, _highWaterMark);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EntityId Spawn(ComponentMask mask)
    {
        int idx;
        if (_freeTop > 0)
        {
            idx = _freeStack[--_freeTop];
        }
        else
        {
            if (_highWaterMark >= _capacity)
                return EntityId.Invalid;
            idx = _highWaterMark++;
        }

        _masks[idx] = mask;
        _transforms[idx] = default;
        _velocities[idx] = default;
        _healths[idx] = default;
        _enemies[idx] = default;
        _projectiles[idx] = default;
        _pickups[idx] = default;
        _activeCount++;
        return new EntityId(idx, _generations[idx]);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool IsAlive(EntityId id) =>
        (uint)id.Index < (uint)_highWaterMark &&
        _masks[id.Index] != ComponentMask.None &&
        _generations[id.Index] == id.Generation;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public EntityId GetIdAt(int index) => new(index, _generations[index]);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void QueueDestroy(int index)
    {
        if ((uint)index < (uint)_highWaterMark && _masks[index] != ComponentMask.None && _destroyCount < _capacity)
        {
            _destroyQueue[_destroyCount++] = index;
        }
    }

    public void FlushDestroyed()
    {
        for (int i = 0; i < _destroyCount; i++)
        {
            int idx = _destroyQueue[i];
            if (_masks[idx] == ComponentMask.None)
                continue;

            _masks[idx] = ComponentMask.None;
            _generations[idx]++;
            _freeStack[_freeTop++] = idx;
            _activeCount--;
        }
        _destroyCount = 0;
    }

    public void Clear()
    {
        Array.Clear(_masks, 0, _highWaterMark);
        _freeTop = 0;
        _highWaterMark = 0;
        _activeCount = 0;
        _destroyCount = 0;
    }

    public void Dispose()
    {
        ArrayPool<ComponentMask>.Shared.Return(_masks);
        ArrayPool<int>.Shared.Return(_generations);
        ArrayPool<int>.Shared.Return(_freeStack);
        ArrayPool<TransformComponent>.Shared.Return(_transforms);
        ArrayPool<VelocityComponent>.Shared.Return(_velocities);
        ArrayPool<HealthComponent>.Shared.Return(_healths);
        ArrayPool<EnemyAiComponent>.Shared.Return(_enemies);
        ArrayPool<ProjectileComponent>.Shared.Return(_projectiles);
        ArrayPool<PickupComponent>.Shared.Return(_pickups);
        ArrayPool<int>.Shared.Return(_destroyQueue);
    }
}
