using System.Numerics;
using BenchmarkDotNet.Attributes;
using BenchmarkDotNet.Running;
using SiPitung.Engine.Ai;
using SiPitung.Engine.Ecs;
using SiPitung.Engine.Physics;
using SiPitung.Shared;

BenchmarkRunner.Run<MythpunkEngineBenchmarks>();

[MemoryDiagnoser]
public class MythpunkEngineBenchmarks
{
    private EcsWorld _world = null!;
    private SpatialGrid2D _grid = null!;
    private MythpunkPhysicsWorld _physics = null!;
    private MythpunkAiSystem _ai = null!;
    private List<(Vector3, Vector3, float, float, Vector3)> _projBuf = null!;

    [GlobalSetup]
    public void Setup()
    {
        _world = new EcsWorld(2048);
        _grid = new SpatialGrid2D(128f);
        _physics = new MythpunkPhysicsWorld();
        _ai = new MythpunkAiSystem();
        _projBuf = new List<(Vector3, Vector3, float, float, Vector3)>(128);

        for (int i = 0; i < 256; i++)
        {
            var id = _world.Spawn(ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health | ComponentMask.Enemy);
            _world.Transforms[id.Index] = new TransformComponent { Position = new Vector3((i % 16) * 3f - 24f, 0f, (i / 16) * 3f - 24f), Radius = 0.8f, Height = 2.2f, Scale = Vector3.One };
            _world.Healths[id.Index] = new HealthComponent { Current = 200f, Max = 200f };
            _world.Enemies[id.Index] = new EnemyAiComponent { Kind = (EnemyKind)(i % 7), StrafeSign = 1f };
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _world.Dispose();
        _physics.Dispose();
    }

    [Benchmark(Description = "Zero-GC ECS + SpatialGrid + 256 Mythpunk AI Tick")]
    public int StepFullCombatFrame()
    {
        _grid.Clear();
        var masks = _world.Masks;
        var transforms = _world.Transforms;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) != 0)
                _grid.Insert(i, transforms[i].Position);
        }

        _projBuf.Clear();
        float dmg = 0f;
        Vector3 knock = Vector3.Zero;
        _ai.Update(_world, _physics, Vector3.Zero, 75f, false, 0.016f, _projBuf, ref dmg, ref knock);
        return _world.ActiveCount;
    }
}
