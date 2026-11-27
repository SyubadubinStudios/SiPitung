using System.Numerics;
using Raylib_cs;
using SiPitung.Engine.Ecs;
using SiPitung.Game.Content;
using SiPitung.Game.Gameplay;
using SiPitung.Shared;

namespace SiPitung.Game.Rendering;

/// <summary>
/// Forward+ PBR 3D World Renderer + First-Person Pusaka Viewmodel + HDR Post-Processing Stack.
/// </summary>
public sealed class MythpunkWorldRenderer : IDisposable
{
    private readonly AssetBank _assets;
    private RenderTexture2D _hdrTarget;
    private RenderTexture2D _weaponPreviewTarget;
    private int _targetW;
    private int _targetH;

    // Cached PBR Shader Uniform Locations (zero per-frame string lookups!)
    private readonly int _locViewPos;
    private readonly int _locSunDir;
    private readonly int _locSunColor;
    private readonly int _locSkyAmb;
    private readonly int _locGndAmb;
    private readonly int _locFogCol;
    private readonly int _locFogDens;
    private readonly int _locTime;
    private readonly int _locMetallic;
    private readonly int _locRoughness;
    private readonly int _locEmissiveBoost;
    private readonly int _locBatikInt;
    private readonly int _locGloryState;
    private readonly int _locEmissiveTint;
    private readonly int _locTriplanarScale;
    private readonly int[] _locPtPos = new int[8];
    private readonly int[] _locPtCol = new int[8];

    // Cached Instanced PBR Shader Uniform Locations (Hardware GPU Instancing!)
    private readonly int _locInstViewPos;
    private readonly int _locInstSunDir;
    private readonly int _locInstSunColor;
    private readonly int _locInstSkyAmb;
    private readonly int _locInstGndAmb;
    private readonly int _locInstFogCol;
    private readonly int _locInstFogDens;
    private readonly int _locInstTime;
    private readonly int _locInstMetallic;
    private readonly int _locInstRoughness;
    private readonly int _locInstEmissiveBoost;
    private readonly int _locInstBatikInt;
    private readonly int _locInstGloryState;
    private readonly int _locInstEmissiveTint;
    private readonly int _locInstTriplanarScale;
    private readonly Matrix4x4[] _skylineInstanceMatrices = new Matrix4x4[12];

    // Cached PostFX Uniform Locations
    private readonly int _locFxRes;
    private readonly int _locFxTime;
    private readonly int _locFxDmg;
    private readonly int _locFxDash;
    private readonly int _locFxGlory;
    private readonly int _locFxShield;

    private readonly Vector4[] _ptPositions = new Vector4[8];
    private readonly Vector4[] _ptColors = new Vector4[8];

    public bool PostProcessingEnabled { get; set; } = true;
    public int LastRenderedEntities { get; private set; }
    public int LastInstancedCount { get; private set; }

    public MythpunkWorldRenderer(AssetBank assets, int initialWidth, int initialHeight)
    {
        _assets = assets;
        EnsureRenderTarget(initialWidth, initialHeight);

        Shader s = _assets.PbrShader;
        _locViewPos = Raylib.GetShaderLocation(s, "uViewPos");
        _locSunDir = Raylib.GetShaderLocation(s, "uSunDir");
        _locSunColor = Raylib.GetShaderLocation(s, "uSunColor");
        _locSkyAmb = Raylib.GetShaderLocation(s, "uSkyAmbient");
        _locGndAmb = Raylib.GetShaderLocation(s, "uGroundAmbient");
        _locFogCol = Raylib.GetShaderLocation(s, "uFogColor");
        _locFogDens = Raylib.GetShaderLocation(s, "uFogDensity");
        _locTime = Raylib.GetShaderLocation(s, "uTime");
        _locMetallic = Raylib.GetShaderLocation(s, "uMetallic");
        _locRoughness = Raylib.GetShaderLocation(s, "uRoughness");
        _locEmissiveBoost = Raylib.GetShaderLocation(s, "uEmissiveBoost");
        _locBatikInt = Raylib.GetShaderLocation(s, "uBatikIntensity");
        _locGloryState = Raylib.GetShaderLocation(s, "uGloryState");
        _locEmissiveTint = Raylib.GetShaderLocation(s, "uEmissiveTint");
        _locTriplanarScale = Raylib.GetShaderLocation(s, "uTriplanarScale");

        for (int i = 0; i < 8; i++)
        {
            _locPtPos[i] = Raylib.GetShaderLocation(s, $"uPointLightPos[{i}]");
            _locPtCol[i] = Raylib.GetShaderLocation(s, $"uPointLightCol[{i}]");
        }

        Shader inst = _assets.PbrInstancedShader;
        _locInstViewPos = Raylib.GetShaderLocation(inst, "uViewPos");
        _locInstSunDir = Raylib.GetShaderLocation(inst, "uSunDir");
        _locInstSunColor = Raylib.GetShaderLocation(inst, "uSunColor");
        _locInstSkyAmb = Raylib.GetShaderLocation(inst, "uSkyAmbient");
        _locInstGndAmb = Raylib.GetShaderLocation(inst, "uGroundAmbient");
        _locInstFogCol = Raylib.GetShaderLocation(inst, "uFogColor");
        _locInstFogDens = Raylib.GetShaderLocation(inst, "uFogDensity");
        _locInstTime = Raylib.GetShaderLocation(inst, "uTime");
        _locInstMetallic = Raylib.GetShaderLocation(inst, "uMetallic");
        _locInstRoughness = Raylib.GetShaderLocation(inst, "uRoughness");
        _locInstEmissiveBoost = Raylib.GetShaderLocation(inst, "uEmissiveBoost");
        _locInstBatikInt = Raylib.GetShaderLocation(inst, "uBatikIntensity");
        _locInstGloryState = Raylib.GetShaderLocation(inst, "uGloryState");
        _locInstEmissiveTint = Raylib.GetShaderLocation(inst, "uEmissiveTint");
        _locInstTriplanarScale = Raylib.GetShaderLocation(inst, "uTriplanarScale");

        // Precompute 12 Cyberpunk Batavia Skyline Monolith transforms for 1-call GPU Instancing!
        // Note: Raylib DrawMeshInstanced uploads row-major C# Matrix4x4 transposed -> Transpose once here!
        for (int i = 0; i < _skylineInstanceMatrices.Length; i++)
        {
            float ang = (i / 12f) * MathF.Tau + 0.18f;
            float h = 24f + (i % 4) * 14f;
            Vector3 pos = new(MathF.Cos(ang) * 68f, h * 0.5f - 2f, MathF.Sin(ang) * 68f);
            Matrix4x4 m = Matrix4x4.CreateScale(8.5f, h, 8.5f)
                        * Matrix4x4.CreateRotationY(ang)
                        * Matrix4x4.CreateTranslation(pos);
            _skylineInstanceMatrices[i] = Matrix4x4.Transpose(m);
        }

        Shader fx = _assets.PostFxShader;
        _locFxRes = Raylib.GetShaderLocation(fx, "uResolution");
        _locFxTime = Raylib.GetShaderLocation(fx, "uTime");
        _locFxDmg = Raylib.GetShaderLocation(fx, "uDamageFlash");
        _locFxDash = Raylib.GetShaderLocation(fx, "uDashAmount");
        _locFxGlory = Raylib.GetShaderLocation(fx, "uGloryZoom");
        _locFxShield = Raylib.GetShaderLocation(fx, "uShieldHit");
    }

    private void EnsureRenderTarget(int w, int h)
    {
        w = Math.Max(320, w);
        h = Math.Max(200, h);
        if (_targetW == w && _targetH == h && _hdrTarget.Id != 0)
            return;
        if (_hdrTarget.Id != 0)
            Raylib.UnloadRenderTexture(_hdrTarget);
        _hdrTarget = Raylib.LoadRenderTexture(w, h);
        Raylib.SetTextureFilter(_hdrTarget.Texture, TextureFilter.Bilinear);
        _targetW = w;
        _targetH = h;
    }

    private void SetMaterialParams(float metallic, float roughness, float emissiveBoost, float batikIntensity, float gloryState, Vector3 emissiveTint, float triplanarScale = 0f)
    {
        Shader s = _assets.PbrShader;
        Raylib.SetShaderValue(s, _locMetallic, metallic, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(s, _locRoughness, roughness, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(s, _locEmissiveBoost, emissiveBoost, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(s, _locBatikInt, batikIntensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(s, _locGloryState, gloryState, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(s, _locEmissiveTint, emissiveTint, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(s, _locTriplanarScale, triplanarScale, ShaderUniformDataType.Float);
    }

    public void RenderCombatFrame(
        CombatSession session,
        Camera3D cam,
        int screenW,
        int screenH,
        RenderTexture2D? compositeTarget = null)
    {
        EnsureRenderTarget(screenW, screenH);
        float time = session.MatchElapsedSec;
        var theme = session.Theme;

        // Populate 8 Dynamic Point Lights: [0] Player Weapon Aura, [1] Central Altar, [2] North Gate, [3] Boss/Totem, [4..7] Live Projectiles & Erupting Hazards!
        var wSpec = MythpunkCatalog.Weapons[(int)session.ActiveWeapon];
        Vector3 wTint = new(wSpec.AccentColor.R / 255f, wSpec.AccentColor.G / 255f, wSpec.AccentColor.B / 255f);
        _ptPositions[0] = new Vector4(cam.Position + session.GetForwardVector() * 1.6f, 10f + session.WeaponKick * 10f);
        _ptColors[0] = new Vector4(wTint, 1.15f + session.WeaponKick * 1.4f);

        Vector3 trimRgb = new(theme.NeonTrimColor.R / 255f, theme.NeonTrimColor.G / 255f, theme.NeonTrimColor.B / 255f);
        _ptPositions[1] = new Vector4(0f, 4.2f, 0f, 28f);
        _ptColors[1] = new Vector4(trimRgb, 1.85f);

        _ptPositions[2] = new Vector4(0f, 6.0f, -34f, 26f);
        _ptColors[2] = new Vector4(1.0f, 0.55f, 0.20f, 1.65f);
        for (int i = 3; i < 8; i++)
        {
            _ptPositions[i] = Vector4.Zero;
            _ptColors[i] = Vector4.Zero;
        }

        var masks = session.World.Masks;
        int dynLightSlot = 4;
        for (int i = 0; i < masks.Length; i++)
        {
            if (_ptPositions[3].W <= 0f && (masks[i] & (ComponentMask.Boss | ComponentMask.Totem)) != 0 && session.World.Healths[i].Current > 0f)
            {
                _ptPositions[3] = new Vector4(session.World.Transforms[i].Position + Vector3.UnitY * 2.8f, 24f);
                _ptColors[3] = new Vector4(1.0f, 0.30f, 0.16f, 2.2f);
            }
            else if (dynLightSlot < 8 && (masks[i] & ComponentMask.Projectile) != 0)
            {
                _ptPositions[dynLightSlot] = new Vector4(session.World.Transforms[i].Position, 11f);
                _ptColors[dynLightSlot] = new Vector4(session.World.Projectiles[i].ColorRgb, 1.85f);
                dynLightSlot++;
            }
        }
        var hzSpan = session.Hazards;
        for (int h = 0; h < hzSpan.Length && dynLightSlot < 8; h++)
        {
            if (hzSpan[h].Erupting)
            {
                _ptPositions[dynLightSlot] = new Vector4(hzSpan[h].Position + Vector3.UnitY * 2.4f, 15f);
                _ptColors[dynLightSlot] = new Vector4(hzSpan[h].Color.R / 255f, hzSpan[h].Color.G / 255f, hzSpan[h].Color.B / 255f, 2.1f);
                dynLightSlot++;
            }
        }

        // Upload frame-global PBR uniforms (standard + instanced shader!)
        Shader pbr = _assets.PbrShader;
        Raylib.SetShaderValue(pbr, _locViewPos, cam.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunDir, theme.SunDir, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunColor, theme.SunColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSkyAmb, theme.SkyAmbient, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locGndAmb, theme.GroundAmbient, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogCol, theme.FogColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogDens, theme.FogDensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(pbr, _locTime, time, ShaderUniformDataType.Float);
        for (int i = 0; i < 8; i++)
        {
            Raylib.SetShaderValue(pbr, _locPtPos[i], _ptPositions[i], ShaderUniformDataType.Vec4);
            Raylib.SetShaderValue(pbr, _locPtCol[i], _ptColors[i], ShaderUniformDataType.Vec4);
        }

        Shader inst = _assets.PbrInstancedShader;
        Raylib.SetShaderValue(inst, _locInstViewPos, cam.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstSunDir, theme.SunDir, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstSunColor, theme.SunColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstSkyAmb, theme.SkyAmbient, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstGndAmb, theme.GroundAmbient, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstFogCol, theme.FogColor, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstFogDens, theme.FogDensity, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstTime, time, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstMetallic, 0.84f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstRoughness, 0.28f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstEmissiveBoost, 0.04f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstBatikInt, 0.65f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstGloryState, 0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(inst, _locInstEmissiveTint, trimRgb, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(inst, _locInstTriplanarScale, 0.14f, ShaderUniformDataType.Float);

        bool useOffscreen = PostProcessingEnabled || compositeTarget.HasValue;
        if (useOffscreen)
            Raylib.BeginTextureMode(_hdrTarget);

        Color clearSky = new(
            (byte)Math.Clamp(theme.FogColor.X * 255f, 6f, 255f),
            (byte)Math.Clamp(theme.FogColor.Y * 255f, 6f, 255f),
            (byte)Math.Clamp(theme.FogColor.Z * 255f, 8f, 255f),
            (byte)255);
        Raylib.ClearBackground(clearSky);

        Raylib.BeginMode3D(cam);

        // 1. Per-Realm Panoramic Mythpunk SkyDome (Jakarta Neraka / Borobudur Cosmic Eclipse / Laut Selatan Dragons!)
        unsafe
        {
            _assets.ModelSkyDome.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = _assets.GetArenaSkybox(session.CurrentArena);
        }
        Rlgl.DisableBackfaceCulling();
        Rlgl.DisableDepthMask();
        Raylib.DrawModelEx(_assets.ModelSkyDome, cam.Position, Vector3.UnitY, -90f + time * 0.4f, Vector3.One, new Color(225, 215, 225, 255));
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();

        // 2. Crisp World-Space Triplanar Batik & Carved Candi Stone Arena Environment
        DrawArenaEnvironment(session, trimRgb, time);

        // 3. ECS Entities (Frustum-checked Enemies, Bosses, Totems, Projectiles, Pickups, Gibs)
        DrawEntities(session, cam, trimRgb, time);

        // 4. Additive Mythpunk VFX (Naga Dragons, Batik Shockwaves, Lightning Bolts, Particles)
        session.Vfx.Draw3D(time);

        // 5. First-Person 3D Pusaka Viewmodel
        DrawFirstPersonWeapon(session, cam, wTint, time);

        Raylib.EndMode3D();

        if (useOffscreen)
        {
            Raylib.EndTextureMode();

            if (compositeTarget.HasValue)
            {
                Raylib.BeginTextureMode(compositeTarget.Value);
                Raylib.ClearBackground(Color.Black);
            }

            Rectangle src = new(0, 0, _hdrTarget.Texture.Width, -_hdrTarget.Texture.Height);
            Rectangle dst = new(0, 0, screenW, screenH);

            if (PostProcessingEnabled)
            {
                Shader fx = _assets.PostFxShader;
                Vector2 res = new(screenW, screenH);
                float dashAmt = session.DashActiveTimer > 0f ? 1f : (session.GrappleActive ? 0.85f : 0f);
                float gloryAmt = Math.Clamp(session.GloryKillSlowMoTimer * 2.2f, 0f, 1f);

                Raylib.SetShaderValue(fx, _locFxRes, res, ShaderUniformDataType.Vec2);
                Raylib.SetShaderValue(fx, _locFxTime, time, ShaderUniformDataType.Float);
                Raylib.SetShaderValue(fx, _locFxDmg, session.DamageFlash, ShaderUniformDataType.Float);
                Raylib.SetShaderValue(fx, _locFxDash, dashAmt, ShaderUniformDataType.Float);
                Raylib.SetShaderValue(fx, _locFxGlory, gloryAmt, ShaderUniformDataType.Float);
                Raylib.SetShaderValue(fx, _locFxShield, session.ShieldFlash, ShaderUniformDataType.Float);

                Raylib.BeginShaderMode(fx);
                Raylib.DrawTexturePro(_hdrTarget.Texture, src, dst, Vector2.Zero, 0f, Color.White);
                Raylib.EndShaderMode();
            }
            else
            {
                Raylib.DrawTexturePro(_hdrTarget.Texture, src, dst, Vector2.Zero, 0f, Color.White);
            }
        }
    }

    /// <summary>
    /// Renders a live 3D Mythpunk rotating diorama behind the Main Menu &amp; Subscreens!
    /// </summary>
    public unsafe void RenderMenuDiorama(float timeSec, int screenW, int screenH, RenderTexture2D? compositeTarget = null)
    {
        EnsureRenderTarget(screenW, screenH);
        Camera3D cam = new()
        {
            Position = new Vector3(MathF.Sin(timeSec * 0.22f) * 2.6f, 2.35f, -8.4f),
            Target = new Vector3(0.2f, 2.0f, 1.5f),
            Up = Vector3.UnitY,
            FovY = 48f,
            Projection = CameraProjection.Perspective
        };

        var theme = MythpunkCatalog.GetArenaTheme(ArenaId.JakartaNeraka);
        Shader pbr = _assets.PbrShader;
        Raylib.SetShaderValue(pbr, _locViewPos, cam.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunDir, theme.SunDir, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunColor, new Vector3(1.55f, 1.02f, 0.52f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSkyAmb, new Vector3(0.32f, 0.18f, 0.26f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locGndAmb, new Vector3(0.14f, 0.09f, 0.10f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogCol, new Vector3(0.06f, 0.03f, 0.06f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogDens, 0.015f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(pbr, _locTime, timeSec, ShaderUniformDataType.Float);

        _ptPositions[0] = new Vector4(0f, 3.0f, -2.5f, 18f);
        _ptColors[0] = new Vector4(1.0f, 0.72f, 0.24f, 2.1f);
        _ptPositions[1] = new Vector4(-3.5f, 2.5f, 1f, 16f);
        _ptColors[1] = new Vector4(0.12f, 0.92f, 0.85f, 1.8f);
        for (int i = 2; i < 8; i++)
        {
            _ptPositions[i] = Vector4.Zero;
            _ptColors[i] = Vector4.Zero;
        }
        for (int i = 0; i < 8; i++)
        {
            Raylib.SetShaderValue(pbr, _locPtPos[i], _ptPositions[i], ShaderUniformDataType.Vec4);
            Raylib.SetShaderValue(pbr, _locPtCol[i], _ptColors[i], ShaderUniformDataType.Vec4);
        }

        Raylib.BeginTextureMode(_hdrTarget);
        Raylib.ClearBackground(new Color(9, 8, 13, 255));
        Raylib.BeginMode3D(cam);

        Rlgl.DisableBackfaceCulling();
        Rlgl.DisableDepthMask();
        Raylib.DrawModelEx(_assets.ModelSkyDome, cam.Position, Vector3.UnitY, 90f + timeSec * 1.2f, Vector3.One, new Color(185, 160, 175, 255));
        Rlgl.EnableDepthMask();
        Rlgl.EnableBackfaceCulling();

        // Crisp Batik Parang obsidian floor + Rodin 3D Candi Bentar Gate + Hero Si Pitung vs Sang Kala & Keris Naga Sasra!
        _assets.ModelArenaCube.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = _assets.TexBatikPamor;
        SetMaterialParams(0.45f, 0.42f, 0.0f, 0.65f, 0f, new Vector3(0.95f, 0.68f, 0.20f), triplanarScale: 0.26f);
        Raylib.DrawModelEx(_assets.ModelArenaCube, new Vector3(0f, -0.5f, 2f), Vector3.UnitY, 0f, new Vector3(44f, 1f, 44f), new Color(165, 165, 182, 255));

        SetMaterialParams(0.24f, 0.60f, 0.06f, 0.0f, 0f, new Vector3(0.95f, 0.68f, 0.20f), triplanarScale: 0f);
        Raylib.DrawModelEx(_assets.ModelCandiBentar, new Vector3(0f, 0f, 8.2f), Vector3.UnitY, 0f, new Vector3(1.08f), Color.White);

        // Heroic Si Pitung 3D Model (Rodin 3D) framed cleanly in the unobstructed center aisle!
        _assets.ApplySiPitungSkeletalFrame(timeSec);
        SetMaterialParams(0.28f, 0.42f, 0.08f, 0.0f, 0f, new Vector3(0.14f, 0.92f, 0.86f), triplanarScale: 0f);
        Raylib.DrawModelEx(_assets.ModelSiPitung, new Vector3(0.62f, 0.0f, -3.65f), Vector3.UnitY, 172f + MathF.Sin(timeSec * 0.9f) * 6f, new Vector3(0.96f), Color.White);

        // Colossal Sang Kala Nusantara Boss (Rodin 3D) looming behind Si Pitung beneath Candi Bentar!
        Model sangKala = _assets.GetBossModel(BossKind.SangKalaNusantara);
        _assets.ApplyBossSkeletalFrame(BossKind.SangKalaNusantara, sangKala, timeSec);
        SetMaterialParams(0.36f, 0.40f, 0.10f, 0.0f, 0f, new Vector3(1.0f, 0.42f, 0.16f), triplanarScale: 0f);
        Raylib.DrawModelEx(sangKala, new Vector3(0.95f, 0.0f, 3.6f), Vector3.UnitY, 184f + MathF.Sin(timeSec) * 8f, new Vector3(0.95f), Color.White);

        // Floating Rotating Legendary Keris Naga Sasra (Rodin 3D)!
        SetMaterialParams(0.58f, 0.24f, 0.18f, 0.0f, 0f, new Vector3(1.0f, 0.78f, 0.22f), triplanarScale: 0f);
        Raylib.DrawModelEx(_assets.GetWeaponModel(WeaponId.KerisNagaSasra),
            new Vector3(0.18f, 2.38f + MathF.Sin(timeSec * 2.2f) * 0.12f, -2.9f),
            Vector3.Normalize(new Vector3(0.18f, 1f, 0.12f)),
            timeSec * 36f,
            new Vector3(1.55f),
            Color.White);

        Raylib.EndMode3D();
        Raylib.EndTextureMode();

        if (compositeTarget.HasValue)
        {
            Raylib.BeginTextureMode(compositeTarget.Value);
            Raylib.ClearBackground(Color.Black);
        }

        Shader fx = _assets.PostFxShader;
        Raylib.SetShaderValue(fx, _locFxRes, new Vector2(screenW, screenH), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(fx, _locFxTime, timeSec, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(fx, _locFxDmg, 0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(fx, _locFxDash, 0f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(fx, _locFxGlory, 0.05f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(fx, _locFxShield, 0f, ShaderUniformDataType.Float);

        Raylib.BeginShaderMode(fx);
        Raylib.DrawTexturePro(_hdrTarget.Texture, new Rectangle(0, 0, _hdrTarget.Texture.Width, -_hdrTarget.Texture.Height), new Rectangle(0, 0, screenW, screenH), Vector2.Zero, 0f, Color.White);
        Raylib.EndShaderMode();
    }

    private unsafe void DrawArenaEnvironment(CombatSession session, Vector3 trimRgb, float time)
    {
        // Floor with crisp world-tiled Batik Pamor metallic texture + glowing cyan/gold circuits!
        _assets.ModelArenaCube.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = _assets.TexBatikPamor;
        SetMaterialParams(0.42f, 0.42f, 0.0f, 0.72f, 0f, trimRgb, triplanarScale: 0.22f);
        Raylib.DrawModelEx(_assets.ModelArenaCube, new Vector3(0f, -0.5f, 0f), Vector3.UnitY, 0f, new Vector3(94f, 1f, 94f), new Color(168, 170, 185, 255));

        // Arena Walls, Pillars & Elevated Altar with Carved Borobudur Stone + Batik Cyber-Conduits
        var obstacles = session.Physics.Obstacles;
        for (int i = 0; i < obstacles.Count; i++)
        {
            var obs = obstacles[i];
            bool neonPillar = obs.MaterialKind == 1;
            _assets.ModelArenaCube.Materials[0].Maps[(int)MaterialMapIndex.Albedo].Texture = neonPillar ? _assets.TexBatikPamor : _assets.TexStoneCandi;
            SetMaterialParams(
                neonPillar ? 0.80f : 0.24f,
                neonPillar ? 0.25f : 0.64f,
                0.0f,
                neonPillar ? 0.72f : 0.48f,
                0f,
                trimRgb,
                triplanarScale: neonPillar ? 0.30f : 0.26f);
            Color tint = neonPillar ? new Color(210, 205, 220, 255) : new Color(215, 205, 198, 255);
            Raylib.DrawModelEx(_assets.ModelArenaCube, obs.Center, Vector3.UnitY, 0f, obs.HalfExtents * 2f, tint);
        }

        // Hardware GPU-Instanced Cyberpunk Batavia Skyline Monoliths (12 Towers in 1 Single GPU Draw Call!)
        Raylib.DrawMeshInstanced(_assets.InstancedCubeMesh, _assets.InstancedMonolithMat, _skylineInstanceMatrices, _skylineInstanceMatrices.Length);
        LastInstancedCount = _skylineInstanceMatrices.Length;

        // Iconic Rodin 3D Candi Bentar Split Temple Gates at North & South Ends!
        SetMaterialParams(0.24f, 0.60f, 0.06f, 0.0f, 0f, trimRgb, triplanarScale: 0f);
        Raylib.DrawModelEx(_assets.ModelCandiBentar, session.CandiGateNorth, Vector3.UnitY, 0f, new Vector3(1.15f), Color.White);
        Raylib.DrawModelEx(_assets.ModelCandiBentar, session.CandiGateSouth, Vector3.UnitY, 180f, new Vector3(1.15f), Color.White);

        // 4 Interactive Rodin 3D Batu Loncat Kanuragan Jump Pads!
        SetMaterialParams(0.45f, 0.34f, 0.16f, 0.0f, 0f, new Vector3(0.10f, 0.94f, 0.86f), triplanarScale: 0f);
        for (int p = 0; p < session.JumpPads.Length; p++)
        {
            Vector3 pad = session.JumpPads[p];
            Raylib.DrawModelEx(_assets.ModelJumpPad, pad, Vector3.UnitY, time * 24f + p * 45f, Vector3.One, Color.White);
        }

        // Sacred Wayang Mandala Ring + Jump Pad Energy Rings + Telegraphed Arena Hazard Zones!
        Raylib.BeginBlendMode(BlendMode.Additive);
        Raylib.DrawCylinderWiresEx(new Vector3(0f, 1.45f, 0f), new Vector3(0f, 1.52f, 0f), 5.2f, 5.2f, 24, session.Theme.NeonTrimColor);
        float padLift = (time * 1.4f) % 1.0f;
        for (int p = 0; p < session.JumpPads.Length; p++)
        {
            Vector3 pad = session.JumpPads[p];
            Raylib.DrawCylinderWiresEx(pad + Vector3.UnitY * (0.35f + padLift * 1.3f), pad + Vector3.UnitY * (0.42f + padLift * 1.3f), 1.15f * (1f - padLift * 0.35f), 1.15f * (1f - padLift * 0.35f), 12, new Color((byte)28, (byte)235, (byte)218, (byte)((1f - padLift) * 210)));
        }

        var hazards = session.Hazards;
        for (int h = 0; h < hazards.Length; h++)
        {
            ref readonly var hz = ref hazards[h];
            float charge = Math.Clamp(hz.Timer / MathF.Max(0.1f, hz.Period - 1.35f), 0f, 1f);
            Color ringCol = new(hz.Color.R, hz.Color.G, hz.Color.B, (byte)(hz.Erupting ? 235 : 80 + charge * 130));
            Raylib.DrawCylinderWiresEx(hz.Position, hz.Position + Vector3.UnitY * 0.08f, hz.Radius, hz.Radius, 20, ringCol);
            if (hz.Erupting)
            {
                Raylib.DrawCylinder(hz.Position, hz.Radius * 0.55f, hz.Radius * 0.18f, 9.5f, 14, new Color(hz.Color.R, hz.Color.G, hz.Color.B, (byte)130));
                Raylib.DrawCylinder(hz.Position, hz.Radius * 0.24f, 0.1f, 10.5f, 10, new Color(255, 240, 195, 175));
            }
        }
        Raylib.EndBlendMode();
    }

    private void DrawEntities(CombatSession session, Camera3D cam, Vector3 trimRgb, float time)
    {
        Vector3 camFwd = Vector3.Normalize(cam.Target - cam.Position);
        var masks = session.World.Masks;
        var transforms = session.World.Transforms;
        var healths = session.World.Healths;
        var enemies = session.World.Enemies;
        var projs = session.World.Projectiles;
        var pickups = session.World.Pickups;

        int rendered = 0;

        for (int i = 0; i < masks.Length; i++)
        {
            ComponentMask m = masks[i];
            if (m == ComponentMask.None) continue;

            ref readonly var tr = ref transforms[i];
            Vector3 toEnt = tr.Position - cam.Position;
            float distSq = toEnt.LengthSquared();

            // Fast Frustum Cone Culling (skip objects > 6m away that are behind the camera!)
            if (distSq > 36f && Vector3.Dot(toEnt / MathF.Sqrt(distSq), camFwd) < -0.35f)
                continue;

            if ((m & ComponentMask.Enemy) != 0 && healths[i].Current > 0f)
            {
                ref readonly var hp = ref healths[i];
                ref readonly var ai = ref enemies[i];
                bool isBoss = (m & ComponentMask.Boss) != 0;

                Model mdl = isBoss ? _assets.GetBossModel(ai.Boss) : _assets.GetEnemyModel(ai.Kind);
                if (isBoss)
                    _assets.ApplyBossSkeletalFrame(ai.Boss, mdl, ai.AnimTime);
                else
                    _assets.ApplyEnemySkeletalFrame(ai.Kind, mdl, ai.AnimTime);

                float gloryState = hp.HitFlashTimer > 0f ? 2f : (hp.IsGloryKillable ? 1f : 0f);
                Vector3 eTint = ai.EnragedByTotem ? new Vector3(1.0f, 0.22f, 0.16f) : trimRgb;
                SetMaterialParams(isBoss ? 0.36f : 0.24f, 0.44f, isBoss ? 0.09f : 0.05f, 0.0f, gloryState, eTint, triplanarScale: 0f);

                // Kinetic procedural combat gait / lunge / hover layered smoothly onto rigged Rodin 3D mesh!
                float strideBob = MathF.Abs(MathF.Sin(ai.AnimTime * 5.5f)) * 0.14f;
                float swayDeg = MathF.Sin(ai.AnimTime * 5.5f) * 6.5f;
                Vector3 drawPos = tr.Position + new Vector3(0f, strideBob, 0f);
                // Rodin 3D characters face +Z natively, matching Atan2(toPlayer.X, toPlayer.Z) directly!
                float yawDeg = tr.Yaw * (180f / MathF.PI) + swayDeg;

                Color bodyTint = hp.FreezeTimer > 0f ? new Color(110, 245, 255, 255) : Color.White;
                // Grounded contact shadow disc beneath enemy/boss
                Raylib.DrawCylinder(new Vector3(tr.Position.X, 0.02f, tr.Position.Z), tr.Radius * 0.92f, tr.Radius * 0.92f, 0.02f, 12, new Color(4, 5, 9, 135));
                Raylib.DrawModelEx(mdl, drawPos, Vector3.UnitY, yawDeg, tr.Scale, bodyTint);

                // Glory Kill / Spirit Capture floating diamond indicator above staggered enemies!
                if (hp.IsGloryKillable || hp.IsCapturable)
                {
                    Color markerCol = hp.IsGloryKillable ? new Color(255, 195, 40, 255) : new Color(28, 238, 215, 255);
                    Vector3 markerPos = drawPos + new Vector3(0f, tr.Height + 0.55f + MathF.Sin(time * 8f) * 0.12f, 0f);
                    Raylib.DrawSphere(markerPos, 0.20f, markerCol);
                }
                rendered++;
            }
            else if ((m & ComponentMask.Totem) != 0 && healths[i].Current > 0f)
            {
                float hitState = healths[i].HitFlashTimer > 0f ? 2f : 0f;
                SetMaterialParams(0.85f, 0.24f, 0.22f, 0.85f, hitState, new Vector3(1.0f, 0.18f, 0.16f), triplanarScale: 0.45f);
                Raylib.DrawModelEx(_assets.ModelTotemNusantara, tr.Position, Vector3.UnitY, time * 48f, Vector3.One, Color.White);
                rendered++;
            }
            else if ((m & ComponentMask.Projectile) != 0)
            {
                ref readonly var pr = ref projs[i];
                Color pCol = new((byte)(pr.ColorRgb.X * 255), (byte)(pr.ColorRgb.Y * 255), (byte)(pr.ColorRgb.Z * 255), (byte)245);
                float r = pr.Behaviour == ProjectileBehaviour.SonicWave ? 0.52f : (pr.SplashRadius > 0f ? 0.28f : 0.16f);
                Raylib.DrawSphere(tr.Position, r, pCol);
                Raylib.DrawSphere(tr.Position, r * 0.52f, Color.White);
                rendered++;
            }
            else if ((m & ComponentMask.Pickup) != 0)
            {
                ref readonly var pk = ref pickups[i];
                Color pkCol = pk.Kind switch
                {
                    PickupKind.HealthJamu => new Color(52, 240, 128, 255),
                    PickupKind.BatikShield => new Color(28, 230, 218, 255),
                    PickupKind.GobogCoin => new Color(255, 202, 55, 255),
                    _ => new Color(255, 140, 45, 255)
                };
                Vector3 pPos = tr.Position + new Vector3(0f, MathF.Sin(pk.BobPhase) * 0.18f, 0f);
                Raylib.DrawCube(pPos, 0.36f, 0.36f, 0.36f, pkCol);
                Raylib.DrawCubeWires(pPos, 0.46f, 0.46f, 0.46f, Color.White);
                rendered++;
            }
        }

        // Draw Co-op Squadmate "Bang Ji'ih" + Any Live Online SignalR Co-op Teammates using Dedicated Si Pitung Rodin 3D Model!
        if (session.CompanionActive || session.RemotePlayers.Count > 0)
            _assets.ApplySiPitungSkeletalFrame(time);
        if (session.CompanionActive)
        {
            SetMaterialParams(0.30f, 0.40f, 0.10f, 0.0f, 0f, new Vector3(0.18f, 0.92f, 0.85f), triplanarScale: 0f);
            Raylib.DrawCylinder(new Vector3(session.CompanionPos.X, 0.02f, session.CompanionPos.Z), 0.65f, 0.65f, 0.02f, 12, new Color(4, 18, 22, 135));
            Raylib.DrawModelEx(_assets.ModelSiPitung, session.CompanionPos, Vector3.UnitY, session.CompanionYaw * 57.3f, new Vector3(1.02f), new Color(210, 250, 248, 255));
        }
        foreach (var remote in session.RemotePlayers.Values)
        {
            SetMaterialParams(0.32f, 0.38f, 0.12f, 0.0f, 0f, new Vector3(1.0f, 0.78f, 0.22f), triplanarScale: 0f);
            Raylib.DrawCylinder(new Vector3(remote.Position.X, 0.02f, remote.Position.Z), 0.65f, 0.65f, 0.02f, 12, new Color(18, 14, 4, 135));
            Raylib.DrawModelEx(_assets.ModelSiPitung, remote.Position, Vector3.UnitY, remote.YawRadians * 57.3f, new Vector3(1.04f), new Color(255, 244, 215, 255));
        }

        // Draw Live BepuPhysics v2 Dynamic Rigid-Body Pusaka Supply Crates (zero-GC stackalloc!)
        Span<SiPitung.Engine.Physics.DynamicDebrisVisual> dynBuf = stackalloc SiPitung.Engine.Physics.DynamicDebrisVisual[32];
        int dynCount = session.Physics.CopyDynamicBodyVisuals(dynBuf);
        if (dynCount > 0)
        {
            SetMaterialParams(0.86f, 0.25f, 0.14f, 0.55f, 0f, trimRgb, triplanarScale: 0.65f);
            for (int d = 0; d < dynCount; d++)
            {
                ref readonly var db = ref dynBuf[d];
                Color dc = new((byte)(db.ColorRgb.X * 255), (byte)(db.ColorRgb.Y * 255), (byte)(db.ColorRgb.Z * 255), (byte)255);
                Raylib.DrawCubeV(db.Position, db.HalfExtents * 2f, dc);
                Raylib.DrawCubeWiresV(db.Position, db.HalfExtents * 2.04f, new Color(226, 168, 62, 220));
            }
        }

        // Draw Physics Ragdoll / Spirit Gib Fragments
        var gibs = session.Physics.Gibs;
        for (int i = 0; i < gibs.Length; i++)
        {
            if (!gibs[i].Active) continue;
            Color gc = new((byte)(gibs[i].ColorRgb.X * 255), (byte)(gibs[i].ColorRgb.Y * 255), (byte)(gibs[i].ColorRgb.Z * 255), (byte)255);
            Raylib.DrawCube(gibs[i].Position, gibs[i].Scale, gibs[i].Scale, gibs[i].Scale, gc);
        }

        LastRenderedEntities = rendered;
    }

    private void DrawFirstPersonWeapon(CombatSession session, Camera3D cam, Vector3 weaponTint, float time)
    {
        Vector3 fwd = Vector3.Normalize(cam.Target - cam.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY));
        Vector3 up = Vector3.Normalize(Vector3.Cross(right, fwd));

        float speed = new Vector2(session.PlayerVel.X, session.PlayerVel.Z).Length();
        float swayX = MathF.Cos(time * 7.5f) * MathF.Min(1f, speed / 15f) * 0.018f;
        float swayY = MathF.Abs(MathF.Sin(time * 7.5f)) * MathF.Min(1f, speed / 15f) * 0.016f;
        float kickBack = session.WeaponKick * 0.065f;
        float slashSweep = MathF.Sin(session.WeaponSlashAnim * MathF.PI) * 0.22f;

        // Positioned inside player's collision cylinder so weapon stays crisp and never clips into walls!
        Vector3 handPos = cam.Position
                        + fwd * (0.48f - kickBack)
                        + right * (0.25f + swayX - slashSweep)
                        - up * (0.20f + swayY);

        // Row-vector camera basis so local +X -> right, +Y -> up, +Z -> -fwd (Blender -Z forward -> cam forward)
        Matrix4x4 basis = new(
            right.X, right.Y, right.Z, 0f,
            up.X,    up.Y,    up.Z,    0f,
            -fwd.X,  -fwd.Y,  -fwd.Z,  0f,
            0f,      0f,      0f,      1f);

        float pitchRecoil = session.WeaponKick * 0.20f;
        float rollSlash = session.WeaponSlashAnim * 0.78f;
        Matrix4x4 localRot = Matrix4x4.CreateFromYawPitchRoll(slashSweep * 1.25f, pitchRecoil, -rollSlash);
        Matrix4x4 scaleMat = Matrix4x4.CreateScale(0.48f);
        Matrix4x4 transMat = Matrix4x4.CreateTranslation(handPos);
        Matrix4x4 world = scaleMat * localRot * basis * transMat;

        SetMaterialParams(0.50f, 0.30f, 0.10f + session.WeaponKick * 0.26f, 0.0f, 0f, weaponTint, triplanarScale: 0f);
        Model wModel = _assets.GetWeaponModel(session.ActiveWeapon);

        Rlgl.PushMatrix();
        unsafe
        {
            Rlgl.MultMatrixf((float*)&world);
        }
        Raylib.DrawModel(wModel, Vector3.Zero, 1f, Color.White);
        Rlgl.PopMatrix();

        // Muzzle flash burst sphere on firing
        if (session.WeaponKick > 0.68f && session.ActiveWeapon != WeaponId.GolokPetir)
        {
            Vector3 muzzle = handPos + fwd * 0.34f + up * 0.03f;
            Color fc = new((byte)(weaponTint.X * 255), (byte)(weaponTint.Y * 255), (byte)(weaponTint.Z * 255), (byte)195);
            Raylib.BeginBlendMode(BlendMode.Additive);
            Raylib.DrawSphere(muzzle, 0.065f * session.WeaponKick, fc);
            Raylib.DrawSphere(muzzle, 0.035f * session.WeaponKick, Color.White);
            Raylib.EndBlendMode();
        }
    }

    /// <summary>
    /// Renders a live rotating 3D PBR studio preview of any of the 9 Nusantara Pusaka weapons
    /// into a dedicated 360x180 FBO texture for the Armory Inspector!
    /// </summary>
    public Texture2D RenderWeaponPreview(WeaponId weapon, float timeSec)
    {
        if (_weaponPreviewTarget.Id == 0)
        {
            _weaponPreviewTarget = Raylib.LoadRenderTexture(360, 180);
            Raylib.SetTextureFilter(_weaponPreviewTarget.Texture, TextureFilter.Bilinear);
        }

        var spec = MythpunkCatalog.Weapons[(int)weapon];
        Vector3 accentRgb = new(spec.AccentColor.R / 255f, spec.AccentColor.G / 255f, spec.AccentColor.B / 255f);

        Camera3D cam = new()
        {
            Position = new Vector3(0f, 0.42f, 1.55f),
            Target = new Vector3(0f, 0.08f, 0f),
            Up = Vector3.UnitY,
            FovY = 38f,
            Projection = CameraProjection.Perspective
        };

        Shader pbr = _assets.PbrShader;
        Raylib.SetShaderValue(pbr, _locViewPos, cam.Position, ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunDir, Vector3.Normalize(new Vector3(-0.4f, -0.6f, -0.7f)), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSunColor, new Vector3(1.6f, 1.45f, 1.2f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locSkyAmb, new Vector3(0.28f, 0.25f, 0.32f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locGndAmb, new Vector3(0.12f, 0.10f, 0.12f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogCol, new Vector3(0.04f, 0.05f, 0.08f), ShaderUniformDataType.Vec3);
        Raylib.SetShaderValue(pbr, _locFogDens, 0.005f, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(pbr, _locTime, timeSec, ShaderUniformDataType.Float);

        Raylib.SetShaderValue(pbr, _locPtPos[0], new Vector4(1.4f, 0.9f, 1.2f, 10f), ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(pbr, _locPtCol[0], new Vector4(accentRgb, 2.2f), ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(pbr, _locPtPos[1], new Vector4(-1.5f, 0.5f, 0.8f, 10f), ShaderUniformDataType.Vec4);
        Raylib.SetShaderValue(pbr, _locPtCol[1], new Vector4(0.95f, 0.72f, 0.25f, 1.8f), ShaderUniformDataType.Vec4);
        for (int i = 2; i < 8; i++)
        {
            Raylib.SetShaderValue(pbr, _locPtPos[i], Vector4.Zero, ShaderUniformDataType.Vec4);
            Raylib.SetShaderValue(pbr, _locPtCol[i], Vector4.Zero, ShaderUniformDataType.Vec4);
        }

        Raylib.BeginTextureMode(_weaponPreviewTarget);
        Raylib.ClearBackground(new Color(12, 15, 22, 255));
        Raylib.BeginMode3D(cam);

        SetMaterialParams(0.48f, 0.28f, 0.12f, 0.0f, 0f, accentRgb, triplanarScale: 0f);
        Raylib.DrawModelEx(
            _assets.GetWeaponModel(weapon),
            new Vector3(0f, 0.06f + MathF.Sin(timeSec * 2.4f) * 0.04f, 0f),
            Vector3.Normalize(new Vector3(0.14f, 1f, 0.08f)),
            timeSec * 48f,
            new Vector3(1.12f),
            Color.White);

        Raylib.BeginBlendMode(BlendMode.Additive);
        Raylib.DrawCylinderWiresEx(new Vector3(0f, -0.32f, 0f), new Vector3(0f, -0.30f, 0f), 0.72f, 0.72f, 20, spec.AccentColor);
        Raylib.EndBlendMode();

        Raylib.EndMode3D();
        Raylib.EndTextureMode();
        return _weaponPreviewTarget.Texture;
    }

    public void Dispose()
    {
        if (_hdrTarget.Id != 0)
            Raylib.UnloadRenderTexture(_hdrTarget);
        if (_weaponPreviewTarget.Id != 0)
            Raylib.UnloadRenderTexture(_weaponPreviewTarget);
    }
}
