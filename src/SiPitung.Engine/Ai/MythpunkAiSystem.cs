using System.Numerics;
using System.Runtime.CompilerServices;
using SiPitung.Engine.Ecs;
using SiPitung.Engine.Physics;
using SiPitung.Shared;

namespace SiPitung.Engine.Ai;

public enum BtStatus : byte { Failure = 0, Success = 1, Running = 2 }

/// <summary>
/// Bitmask World-State Goal-Oriented Action Planner (GOAP) for Mythpunk enemy tactics.
/// </summary>
[Flags]
public enum GoapWorldFlags : ushort
{
    None = 0,
    HasLineOfSight = 1 << 0,
    InMeleeRange = 1 << 1,
    InOptimalRange = 1 << 2,
    SpecialReady = 1 << 3,
    PlayerShielded = 1 << 4,
    AllyNeedsShield = 1 << 5,
    HasSquadToken = 1 << 6
}

public static class GoapPlanner
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static AiActionType ChooseTacticalPlan(EnemyKind kind, BossKind boss, GoapWorldFlags state, float utilityLeap, float utilityRanged, float utilityBlink)
    {
        if (boss != BossKind.None)
        {
            if ((state & GoapWorldFlags.SpecialReady) != 0 && utilityLeap >= utilityRanged)
                return AiActionType.LeapSlam;
            if ((state & GoapWorldFlags.InMeleeRange) != 0)
                return AiActionType.MeleeStrike;
            return utilityRanged > 0.45f ? AiActionType.RangedBarrage : AiActionType.Advance;
        }

        return kind switch
        {
            EnemyKind.WeweGombel when (state & (GoapWorldFlags.AllyNeedsShield | GoapWorldFlags.SpecialReady)) == (GoapWorldFlags.AllyNeedsShield | GoapWorldFlags.SpecialReady)
                => AiActionType.ShieldAllies,
            EnemyKind.Kuntilanak when utilityBlink > 0.65f && (state & GoapWorldFlags.SpecialReady) != 0
                => AiActionType.PhaseBlink,
            EnemyKind.Genderuwo or EnemyKind.ButoIjo or EnemyKind.PocongBerserk when utilityLeap > 0.60f && (state & GoapWorldFlags.SpecialReady) != 0
                => AiActionType.LeapSlam,
            EnemyKind.LeakBali or EnemyKind.Kuntilanak or EnemyKind.WeweGombel when (state & GoapWorldFlags.InOptimalRange) != 0 && (state & GoapWorldFlags.HasLineOfSight) != 0
                => AiActionType.RangedBarrage,
            _ when (state & GoapWorldFlags.InMeleeRange) != 0 && (state & GoapWorldFlags.HasSquadToken) != 0
                => AiActionType.MeleeStrike,
            _ when (state & GoapWorldFlags.HasSquadToken) == 0
                => AiActionType.Flank,
            _ => AiActionType.Advance
        };
    }
}

/// <summary>
/// Obstacle-avoidance NavGrid steering + Squad Combat Token Coordinator + Behavior Tree / Utility AI evaluator.
/// </summary>
public sealed class MythpunkAiSystem
{
    public const int MaxSimultaneousMeleeAttackers = 5;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static float ScoreResponseCurve(float normalizedValue, float exponent = 1.5f) =>
        MathF.Pow(Math.Clamp(normalizedValue, 0f, 1f), exponent);

    public Vector3 ComputeNavSteering(Vector3 from, Vector3 target, MythpunkPhysicsWorld physics, float strafeSign)
    {
        Vector3 toTarget = target - from;
        toTarget.Y = 0f;
        float dist = toTarget.Length();
        if (dist < 0.001f)
            return Vector3.UnitZ;

        Vector3 forward = toTarget / dist;
        Vector3 probeOrigin = from + new Vector3(0f, 1.0f, 0f);
        if (!physics.RayHitsObstacle(probeOrigin, forward, MathF.Min(dist, 4.2f), out _))
            return forward;

        // Steer around pillars/temples using dual feeler rays
        Vector3 right = new(-forward.Z, 0f, forward.X);
        Vector3 feelerA = Vector3.Normalize(forward + right * (0.85f * strafeSign));
        if (!physics.RayHitsObstacle(probeOrigin, feelerA, 3.8f, out _))
            return feelerA;

        Vector3 feelerB = Vector3.Normalize(forward - right * (0.85f * strafeSign));
        if (!physics.RayHitsObstacle(probeOrigin, feelerB, 3.8f, out _))
            return feelerB;

        return right * strafeSign;
    }

    public void Update(
        EcsWorld world,
        MythpunkPhysicsWorld physics,
        Vector3 playerPos,
        float playerShield,
        bool totemActive,
        float dt,
        List<(Vector3 Origin, Vector3 Direction, float Speed, float Damage, Vector3 Color)> spawnedEnemyProjectiles,
        ref float meleeDamageToPlayer,
        ref Vector3 meleeKnockbackToPlayer)
    {
        var masks = world.Masks;
        var transforms = world.Transforms;
        var velocities = world.Velocities;
        var healths = world.Healths;
        var enemies = world.Enemies;

        // Squad Director: allocate melee attack tokens to closest aggressive units so squad flanks naturally
        int grantedTokens = 0;
        bool anyDamagedAlly = false;
        for (int i = 0; i < masks.Length; i++)
        {
            if ((masks[i] & ComponentMask.Enemy) == 0) continue;
            if (healths[i].Current < healths[i].Max * 0.8f)
                anyDamagedAlly = true;
        }

        for (int i = 0; i < masks.Length; i++)
        {
            const ComponentMask req = ComponentMask.Enemy | ComponentMask.Transform | ComponentMask.Velocity | ComponentMask.Health;
            if ((masks[i] & req) != req)
                continue;

            ref var tr = ref transforms[i];
            ref var vel = ref velocities[i];
            ref var hp = ref healths[i];
            ref var ai = ref enemies[i];

            if (hp.Current <= 0f)
                continue;

            ai.EnragedByTotem = totemActive;
            float speedMul = totemActive ? 1.28f : 1.0f;

            if (hp.HitFlashTimer > 0f) hp.HitFlashTimer -= dt;
            if (hp.BurnTimer > 0f)
            {
                hp.BurnTimer -= dt;
                hp.Current -= 14f * dt;
                if (hp.Current <= 0f)
                {
                    hp.Current = 0f;
                    continue;
                }
            }
            if (hp.FreezeTimer > 0f)
            {
                hp.FreezeTimer -= dt;
                vel.Knockback *= MathF.Max(0f, 1f - 7.5f * dt);
                vel.Linear.X *= 0.85f;
                vel.Linear.Z *= 0.85f;
                if (!vel.Flying) vel.Linear.Y -= 24f * dt;
                else vel.Linear.Y *= 0.85f;
                Vector3 fVel = vel.Linear + vel.Knockback;
                tr.Position = physics.ResolveCharacterMove(tr.Position, ref fVel, tr.Radius, tr.Height, dt, out bool fGrounded);
                vel.Grounded = fGrounded;
                if (!vel.Flying) vel.Linear.Y = fVel.Y;
                continue;
            }
            if (hp.StaggerTimer > 0f)
            {
                hp.StaggerTimer -= dt;
                ai.CurrentAction = AiActionType.Staggered;
                ai.AnimClip = CharacterAnimClip.Stagger;
                ai.AnimTime += dt;
                vel.Knockback *= MathF.Max(0f, 1f - 7.5f * dt);
                vel.Linear.X *= 0.82f;
                vel.Linear.Z *= 0.82f;
                if (!vel.Flying) vel.Linear.Y -= 24f * dt;
                Vector3 sVel = vel.Linear + vel.Knockback;
                tr.Position = physics.ResolveCharacterMove(tr.Position, ref sVel, tr.Radius, tr.Height, dt, out bool sGrounded);
                vel.Grounded = sGrounded;
                if (!vel.Flying) vel.Linear.Y = sVel.Y;
                continue;
            }

            ai.AttackCooldown = MathF.Max(0f, ai.AttackCooldown - dt * speedMul);
            ai.AttackAnimTimer = MathF.Max(0f, ai.AttackAnimTimer - dt);
            ai.SpecialCooldown = MathF.Max(0f, ai.SpecialCooldown - dt * speedMul);
            ai.ActionTimer = MathF.Max(0f, ai.ActionTimer - dt);

            Vector3 toPlayer = playerPos - tr.Position;
            Vector3 flatToPlayer = new(toPlayer.X, 0f, toPlayer.Z);
            float dist = flatToPlayer.Length();
            Vector3 dirToPlayer = dist > 0.001f ? flatToPlayer / dist : Vector3.UnitZ;

            tr.Yaw = MathF.Atan2(dirToPlayer.X, dirToPlayer.Z);

            //Squad token assignment
            ai.HasAttackToken = ai.Boss != BossKind.None || dist < 12f && grantedTokens < MaxSimultaneousMeleeAttackers;
            if (ai.HasAttackToken && ai.Boss == BossKind.None)
                grantedTokens++;

            // Boss Multi-Phase Behavior Tree check
            if (ai.Boss != BossKind.None)
            {
                float hpRatio = hp.Current / MathF.Max(1f, hp.Max);
                ai.Phase = hpRatio < 0.35f ? 3 : (hpRatio < 0.68f ? 2 : 1);
                speedMul *= 1f + (ai.Phase - 1) * 0.18f;
            }

            Vector3 losDir = SafeNormalize(toPlayer + new Vector3(0, 0.5f, 0), dirToPlayer);
            bool hasLos = !physics.RayHitsObstacle(tr.Position + new Vector3(0, 1.3f, 0), losDir, MathF.Min(dist, 36f), out _);
            float meleeRange = tr.Radius + 2.35f;
            float optimalRange = ai.Kind is EnemyKind.LeakBali or EnemyKind.Kuntilanak or EnemyKind.WeweGombel ? 18f : 4f;

            GoapWorldFlags flags = GoapWorldFlags.None;
            if (hasLos) flags |= GoapWorldFlags.HasLineOfSight;
            if (dist <= meleeRange) flags |= GoapWorldFlags.InMeleeRange;
            if (dist >= 6f && dist <= optimalRange + 8f) flags |= GoapWorldFlags.InOptimalRange;
            if (ai.SpecialCooldown <= 0f) flags |= GoapWorldFlags.SpecialReady;
            if (playerShield > 15f) flags |= GoapWorldFlags.PlayerShielded;
            if (anyDamagedAlly) flags |= GoapWorldFlags.AllyNeedsShield;
            if (ai.HasAttackToken) flags |= GoapWorldFlags.HasSquadToken;

            float utilLeap = ScoreResponseCurve(1f - Math.Clamp(MathF.Abs(dist - 11f) / 11f, 0f, 1f), 1.2f);
            float utilRanged = hasLos ? ScoreResponseCurve(Math.Clamp(dist / 22f, 0.2f, 1f), 1.1f) : 0f;
            float utilBlink = ScoreResponseCurve(Math.Clamp((20f - dist) / 20f, 0f, 1f), 1.3f);

            if (ai.ActionTimer <= 0f)
            {
                ai.CurrentAction = GoapPlanner.ChooseTacticalPlan(ai.Kind, ai.Boss, flags, utilLeap, utilRanged, utilBlink);
                ai.ActionTimer = 0.32f;
            }

            float moveSpeed = GetBaseSpeed(ai.Kind, ai.Boss) * speedMul;
            Vector3 steer = ComputeNavSteering(tr.Position, playerPos, physics, ai.StrafeSign == 0 ? 1f : ai.StrafeSign);
            Vector3 right = new(-steer.Z, 0f, steer.X);

            switch (ai.CurrentAction)
            {
                case AiActionType.Advance:
                    vel.Linear.X = steer.X * moveSpeed;
                    vel.Linear.Z = steer.Z * moveSpeed;
                    break;

                case AiActionType.Flank:
                    Vector3 flankDir = SafeNormalize(steer * 0.45f + right * (ai.StrafeSign == 0 ? 1f : ai.StrafeSign) * 0.88f, steer);
                    vel.Linear.X = flankDir.X * (moveSpeed * 0.92f);
                    vel.Linear.Z = flankDir.Z * (moveSpeed * 0.92f);
                    break;

                case AiActionType.PhaseBlink:
                    // Kuntilanak ghostly blink side-step — one-shot teleport clamped safely inside arena & outside solid pillars!
                    Vector3 blinkTarget = tr.Position + right * (ai.StrafeSign * 5.5f) + dirToPlayer * 2.5f;
                    tr.Position = physics.FindSafePosition(blinkTarget, tr.Radius, tr.Height);
                    ai.StrafeSign = -ai.StrafeSign;
                    ai.SpecialCooldown = 4.2f;
                    ai.CurrentAction = AiActionType.Advance;
                    ai.ActionTimer = 0.35f;
                    break;

                case AiActionType.LeapSlam:
                    // One-shot leaping impulse — immediately transitions back to Advance so gravity pulls the enemy cleanly to the floor!
                    vel.Linear.X = dirToPlayer.X * (moveSpeed * 1.95f);
                    vel.Linear.Z = dirToPlayer.Z * (moveSpeed * 1.95f);
                    if (!vel.Flying && (vel.Grounded || tr.Position.Y <= 0.25f))
                        vel.Linear.Y = 9.2f;
                    ai.SpecialCooldown = ai.Boss != BossKind.None ? 3.4f : 4.8f;
                    ai.CurrentAction = AiActionType.Advance;
                    ai.ActionTimer = 0.55f;
                    break;

                case AiActionType.ShieldAllies:
                    // Wewe Gombel empowers nearby spirits with astral shield (one-shot cast per cooldown)!
                    for (int k = 0; k < masks.Length; k++)
                    {
                        if ((masks[k] & ComponentMask.Enemy) == 0) continue;
                        if (Vector3.DistanceSquared(transforms[k].Position, tr.Position) < 196f)
                            healths[k].Shield = MathF.Min(60f, healths[k].Shield + 25f);
                    }
                    ai.AttackAnimTimer = 0.72f;
                    ai.SpecialCooldown = 6.5f;
                    ai.CurrentAction = AiActionType.Flank;
                    ai.ActionTimer = 0.45f;
                    break;

                case AiActionType.MeleeStrike:
                    vel.Linear.X = dirToPlayer.X * (moveSpeed * 0.4f);
                    vel.Linear.Z = dirToPlayer.Z * (moveSpeed * 0.4f);
                    if (ai.AttackCooldown <= 0f && dist <= meleeRange + 0.65f)
                    {
                        float dmg = GetMeleeDamage(ai.Kind, ai.Boss) * (totemActive ? 1.25f : 1f);
                        meleeDamageToPlayer += dmg;
                        meleeKnockbackToPlayer += dirToPlayer * 9.5f;
                        ai.AttackCooldown = ai.Boss != BossKind.None ? 0.95f : 1.15f;
                        ai.AttackAnimTimer = 0.72f;
                    }
                    break;

                case AiActionType.RangedBarrage:
                    Vector3 strafeVel = right * (ai.StrafeSign * moveSpeed * 0.72f);
                    vel.Linear.X = strafeVel.X;
                    vel.Linear.Z = strafeVel.Z;
                    if (ai.AttackCooldown <= 0f)
                    {
                        Vector3 muzzle = tr.Position + new Vector3(0f, tr.Height * 0.68f, 0f) + dirToPlayer * 0.8f;
                        Vector3 aim = SafeNormalize((playerPos + new Vector3(0f, 1.0f, 0f)) - muzzle, dirToPlayer);
                        int count = ai.Boss != BossKind.None ? (1 + ai.Phase * 2) : 1;
                        Vector3 pCol = ai.Kind == EnemyKind.Kuntilanak ? new Vector3(0.15f, 0.95f, 0.88f) : new Vector3(1.0f, 0.32f, 0.08f);
                        for (int s = 0; s < count; s++)
                        {
                            float spread = (s - (count - 1) * 0.5f) * 0.11f;
                            Vector3 shotDir = SafeNormalize(aim + right * spread, aim);
                            spawnedEnemyProjectiles.Add((muzzle, shotDir, 24f + ai.Phase * 3f, ai.Boss != BossKind.None ? 14f : 9f, pCol));
                        }
                        ai.AttackCooldown = ai.Boss != BossKind.None ? MathF.Max(0.65f, 1.45f - ai.Phase * 0.25f) : 1.85f;
                        ai.AttackAnimTimer = 0.76f;
                    }
                    break;
            }

            // Personal space: enemies strike from melee range instead of walking into the player's capsule
            // (otherwise their model swallows the first-person camera and crowds stack on one point).
            float personalSpace = tr.Radius + 0.95f;
            if (dist < personalSpace)
            {
                float inward = vel.Linear.X * dirToPlayer.X + vel.Linear.Z * dirToPlayer.Z;
                if (inward > 0f)
                {
                    vel.Linear.X -= dirToPlayer.X * inward;
                    vel.Linear.Z -= dirToPlayer.Z * inward;
                }
                float push = MathF.Min(personalSpace - dist, 6f * dt);
                tr.Position.X -= dirToPlayer.X * push;
                tr.Position.Z -= dirToPlayer.Z * push;
            }

            // Integrate enemy physics + knockback
            vel.Knockback *= MathF.Max(0f, 1f - 7.5f * dt);
            if (!vel.Flying)
            {
                vel.Linear.Y -= 24f * dt;
            }
            else
            {
                float hoverTarget = 1.35f + MathF.Sin(ai.AnimTime * 2.4f) * 0.35f;
                vel.Linear.Y = Math.Clamp((hoverTarget - tr.Position.Y) * 4.5f, -12f, 12f);
            }

            Vector3 totalVel = vel.Linear + vel.Knockback;
            tr.Position = physics.ResolveCharacterMove(tr.Position, ref totalVel, tr.Radius, tr.Height, dt, out bool grounded);
            vel.Grounded = grounded;
            if (!vel.Flying) vel.Linear.Y = totalVel.Y;

            // Select state-driven skeletal animation clip (Idle, Walk, Run, Jump, Attack, Stagger)
            float horizSpeed = MathF.Sqrt(vel.Linear.X * vel.Linear.X + vel.Linear.Z * vel.Linear.Z);
            CharacterAnimClip nextClip;
            if (hp.IsGloryKillable)
                nextClip = CharacterAnimClip.Stagger;
            else if (ai.AttackAnimTimer > 0f || ai.CurrentAction == AiActionType.MeleeStrike)
                nextClip = CharacterAnimClip.Attack;
            else if ((!vel.Grounded && !vel.Flying && (MathF.Abs(vel.Linear.Y) > 1.4f || tr.Position.Y > 0.45f)) || ai.CurrentAction == AiActionType.LeapSlam)
                nextClip = CharacterAnimClip.Jump;
            else if (horizSpeed >= 6.4f)
                nextClip = CharacterAnimClip.Run;
            else if (horizSpeed >= 1.1f)
                nextClip = CharacterAnimClip.Walk;
            else
                nextClip = CharacterAnimClip.Idle;

            if (nextClip != ai.AnimClip && nextClip is CharacterAnimClip.Attack or CharacterAnimClip.Jump)
                ai.AnimTime = 0f;
            ai.AnimClip = nextClip;

            float animSpeedMul = nextClip switch
            {
                CharacterAnimClip.Run => Math.Clamp(horizSpeed / 8.0f, 0.85f, 1.55f),
                CharacterAnimClip.Walk => Math.Clamp(horizSpeed / 5.5f, 0.75f, 1.35f),
                CharacterAnimClip.Attack => 1.15f * speedMul,
                _ => 1.0f * speedMul
            };
            ai.AnimTime += dt * animSpeedMul;
        }
    }

    private static Vector3 SafeNormalize(Vector3 v, Vector3 fallback)
    {
        float lenSq = v.LengthSquared();
        return lenSq > 1e-6f && float.IsFinite(lenSq) ? v / MathF.Sqrt(lenSq) : fallback;
    }

    private static float GetBaseSpeed(EnemyKind kind, BossKind boss)
    {
        if (boss != BossKind.None)
        {
            return boss switch
            {
                BossKind.GatotkacaKorup => 10.5f,
                BossKind.SangKalaNusantara => 8.2f,
                BossKind.PanglimaLautSelatan => 9.2f,
                _ => 8.8f
            };
        }
        return kind switch
        {
            EnemyKind.PocongBerserk => 11.8f,
            EnemyKind.Palasik => 12.6f,
            EnemyKind.Kuntilanak => 9.4f,
            EnemyKind.Genderuwo => 7.8f,
            EnemyKind.ButoIjo => 6.2f,
            EnemyKind.LeakBali => 8.5f,
            EnemyKind.WeweGombel => 7.2f,
            _ => 8.0f
        };
    }

    private static float GetMeleeDamage(EnemyKind kind, BossKind boss)
    {
        if (boss != BossKind.None) return 22f;
        return kind switch
        {
            EnemyKind.ButoIjo => 18f,
            EnemyKind.Genderuwo => 15f,
            EnemyKind.PocongBerserk => 13f,
            EnemyKind.Palasik => 10f,
            _ => 9f
        };
    }
}
