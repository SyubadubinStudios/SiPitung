using System.Numerics;
using Raylib_cs;
using SiPitung.Engine.Localization;
using SiPitung.Game.Gameplay;
using SiPitung.Game.Rendering;
using SiPitung.Game.Ui;

namespace SiPitung.Game.Platform;

public enum TouchButton
{
    Fire,
    AltFire,
    Jump,
    Dash,
    Slide,
    Parry,
    Grapple,
    Glory,
    Capture,
    Khodam1,
    Khodam2,
    Pause,
    Count
}

/// <summary>
/// Multi-touch "Pencak Silat" combat controls for Android: floating move joystick on the left,
/// free-look drag on the right, a thumb-arc of action buttons around a large FIRE button,
/// and tap-to-select on the weapon panel / radial Pusaka weapon wheel.
/// Fully pointer-id based, so any number of fingers can move, look, fire and dash at the same time.
/// </summary>
public sealed class TouchControls
{
    private enum Role { None, Joystick, Look, Button, Wheel, WeaponPanel }

    private struct Pointer
    {
        public int Id;
        public Role Role;
        public TouchButton Button;
        public Vector2 Start;
        public Vector2 Last;
        public bool Seen;
    }

    private const int MaxPointers = 10;
    private readonly Pointer[] _pointers = new Pointer[MaxPointers];
    private int _pointerCount;

    private readonly bool[] _held = new bool[(int)TouchButton.Count];
    private readonly bool[] _pressed = new bool[(int)TouchButton.Count];
    private readonly Vector2[] _btnCenter = new Vector2[(int)TouchButton.Count];
    private readonly float[] _btnRadius = new float[(int)TouchButton.Count];

    private readonly AssetBank _assets;
    private Vector2 _joyCenter;
    private Vector2 _joyKnob;
    private bool _joyActive;
    private int _sw;
    private int _sh;
    private Rectangle _weaponPanel;

    /// <summary>Look sensitivity multiplier relative to mouse sensitivity (touch drags cover more pixels).</summary>
    public float LookScale { get; set; } = 0.85f;

    public Vector2 LookDelta { get; private set; }
    public Vector2 MoveAxis { get; private set; }
    public bool WheelOpen { get; set; }
    public Vector2? WheelPointer { get; private set; }

    /// <summary>Weapon slot (0-8) tapped directly on the HUD weapon panel this frame, or -1.</summary>
    public int WeaponSlotTapped { get; private set; } = -1;

    public bool Enabled { get; set; } = true;

    public TouchControls(AssetBank assets)
    {
        _assets = assets;
    }

    public bool IsHeld(TouchButton b) => Enabled && _held[(int)b];
    public bool WasPressed(TouchButton b) => Enabled && _pressed[(int)b];

    private float JoyRadius => 92f * Scale;
    private float Scale => Math.Clamp(_sh / 800f, 0.72f, 1.15f);

    private void Layout(int sw, int sh)
    {
        _sw = sw;
        _sh = sh;
        float s = Scale;
        Vector2 f = new(sw - 170f * s, sh - 290f * s);

        void Set(TouchButton b, Vector2 c, float r)
        {
            _btnCenter[(int)b] = c;
            _btnRadius[(int)b] = r * s;
        }

        Set(TouchButton.Fire, f, 66f);
        Set(TouchButton.AltFire, f + new Vector2(-158f, 48f) * s, 40f);
        Set(TouchButton.Dash, f + new Vector2(-150f, -82f) * s, 40f);
        Set(TouchButton.Parry, f + new Vector2(-58f, -162f) * s, 38f);
        Set(TouchButton.Jump, f + new Vector2(88f, -128f) * s, 46f);
        Set(TouchButton.Slide, f + new Vector2(108f, 62f) * s, 34f);
        Set(TouchButton.Grapple, f + new Vector2(-262f, -10f) * s, 36f);
        Set(TouchButton.Glory, f + new Vector2(-262f, -122f) * s, 38f);
        Set(TouchButton.Capture, f + new Vector2(-170f, -214f) * s, 38f);
        Set(TouchButton.Khodam1, new Vector2(70f * s, sh * 0.40f), 36f);
        Set(TouchButton.Khodam2, new Vector2(70f * s, sh * 0.40f + 88f * s), 36f);
        Set(TouchButton.Pause, new Vector2(sw * 0.5f, 34f * s), 26f);

        // Mirrors the bottom-right Pusaka arsenal panel drawn by MythpunkUiSystem.DrawCombatHud.
        _weaponPanel = new Rectangle(sw - 452f, sh - 144f, 428f, 118f);
    }

    /// <summary>Call once per frame before gameplay reads <see cref="GameInput"/>.</summary>
    public void Update(int sw, int sh, bool combatActive)
    {
        Layout(sw, sh);
        Array.Clear(_pressed);
        Array.Clear(_held);
        WeaponSlotTapped = -1;
        LookDelta = Vector2.Zero;
        MoveAxis = Vector2.Zero;
        _joyActive = false;

        for (int i = 0; i < _pointerCount; i++) _pointers[i].Seen = false;

        int count = Math.Min(Raylib.GetTouchPointCount(), MaxPointers);
        for (int t = 0; t < count; t++)
        {
            int id = Raylib.GetTouchPointId(t);
            Vector2 pos = Raylib.GetTouchPosition(t);
            int slot = FindPointer(id);
            if (slot < 0)
            {
                if (_pointerCount >= MaxPointers) continue;
                slot = _pointerCount++;
                _pointers[slot] = new Pointer { Id = id, Start = pos, Last = pos, Role = Role.None };
                if (combatActive) AssignRole(ref _pointers[slot], pos);
            }

            ref Pointer p = ref _pointers[slot];
            p.Seen = true;
            Vector2 delta = pos - p.Last;
            p.Last = pos;
            if (!combatActive) continue;

            switch (p.Role)
            {
                case Role.Joystick:
                {
                    Vector2 off = pos - p.Start;
                    float len = off.Length();
                    float r = JoyRadius;
                    if (len > r)
                    {
                        // Floating joystick follows the thumb when dragged past its rim.
                        p.Start += off * ((len - r) / len);
                        off = pos - p.Start;
                        len = r;
                    }
                    _joyActive = true;
                    _joyCenter = p.Start;
                    _joyKnob = pos;
                    Vector2 axis = off / r;
                    if (axis.Length() < 0.12f) axis = Vector2.Zero;
                    MoveAxis = new Vector2(axis.X, -axis.Y);
                    break;
                }
                case Role.Look:
                    LookDelta += delta * LookScale;
                    break;
                case Role.Button:
                    _held[(int)p.Button] = true;
                    // Fire doubles as an aim pad: drag while shooting to track demons.
                    if (p.Button == TouchButton.Fire) LookDelta += delta * LookScale;
                    break;
            }
        }

        // Drop released pointers.
        for (int i = _pointerCount - 1; i >= 0; i--)
        {
            if (_pointers[i].Seen) continue;
            _pointers[i] = _pointers[_pointerCount - 1];
            _pointerCount--;
        }

        if (!combatActive)
        {
            WheelOpen = false;
            WheelPointer = null;
        }
    }

    private void AssignRole(ref Pointer p, Vector2 pos)
    {
        if (WheelOpen)
        {
            // Any tap while the slow-mo wheel is open picks a weapon (or closes it from the panel).
            if (Raylib.CheckCollisionPointRec(pos, _weaponPanel))
            {
                WheelOpen = false;
                WheelPointer = null;
                p.Role = Role.WeaponPanel;
                return;
            }
            WheelPointer = pos;
            p.Role = Role.Wheel;
            _pendingWheelClose = true;
            return;
        }

        for (int b = 0; b < (int)TouchButton.Count; b++)
        {
            float r = _btnRadius[b] * 1.18f; // generous hit area
            if (Vector2.DistanceSquared(pos, _btnCenter[b]) <= r * r)
            {
                p.Role = Role.Button;
                p.Button = (TouchButton)b;
                _pressed[b] = true;
                return;
            }
        }

        if (Raylib.CheckCollisionPointRec(pos, _weaponPanel))
        {
            p.Role = Role.WeaponPanel;
            for (int w = 0; w < 9; w++)
            {
                Rectangle slot = new(_weaponPanel.X + 14f + w * 30f, _weaponPanel.Y + 42f, 30f, 34f);
                if (Raylib.CheckCollisionPointRec(pos, slot))
                {
                    WeaponSlotTapped = w;
                    return;
                }
            }
            WheelOpen = true;
            WheelPointer = null;
            return;
        }

        if (pos.X < _sw * 0.42f && pos.Y > _sh * 0.22f)
        {
            p.Role = Role.Joystick;
            p.Start = pos;
            return;
        }

        p.Role = Role.Look;
    }

    private bool _pendingWheelClose;

    /// <summary>Called after the weapon wheel has consumed <see cref="WheelPointer"/> for this frame.</summary>
    public void AfterWheelDrawn()
    {
        if (_pendingWheelClose)
        {
            _pendingWheelClose = false;
            WheelOpen = false;
            WheelPointer = null;
        }
    }

    private int FindPointer(int id)
    {
        for (int i = 0; i < _pointerCount; i++)
        {
            if (_pointers[i].Id == id) return i;
        }
        return -1;
    }

    /// <summary>Draws the translucent Kuningan-brass touch overlay on top of the combat HUD.</summary>
    public void Draw(CombatSession session)
    {
        if (!Enabled || _sw == 0) return;
        if (session.PlayerDefeated || session.ArenaCleared) return;

        float s = Scale;

        // Move joystick (ghost hint when idle).
        Vector2 jc = _joyActive ? _joyCenter : new Vector2(200f * s, _sh - 270f * s);
        Vector2 jk = _joyActive ? _joyKnob : jc;
        byte ja = (byte)(_joyActive ? 120 : 55);
        Raylib.DrawCircleV(jc, JoyRadius, new Color((byte)8, (byte)10, (byte)16, ja));
        Raylib.DrawCircleLines((int)jc.X, (int)jc.Y, JoyRadius, new Color((byte)240, (byte)196, (byte)88, (byte)(ja + 60)));
        Raylib.DrawCircleV(jk, 38f * s, new Color((byte)240, (byte)196, (byte)88, (byte)(_joyActive ? 170 : 70)));

        if (WheelOpen) return;

        bool gloryReady = session.AimPromptText.Contains("GLORY", StringComparison.OrdinalIgnoreCase) ||
                          session.AimPromptText.Contains("TEBASAN", StringComparison.OrdinalIgnoreCase);
        bool captureReady = !gloryReady && session.AimPromptText.Length > 0;

        DrawBtn(TouchButton.Fire, Loc.Pick("TEMBAK", "FIRE"), MythpunkUiSystem.BaraNaga, true, 0f);
        DrawBtn(TouchButton.AltFire, Loc.Pick("ALT", "ALT"), MythpunkUiSystem.KuninganPusaka, true, 0f);
        DrawBtn(TouchButton.Jump, Loc.Pick("LOMPAT", "JUMP"), MythpunkUiSystem.GiokSakti, session.JumpsRemaining > 0, 0f);
        DrawBtn(TouchButton.Dash, Loc.Pick("DASH", "DASH"), MythpunkUiSystem.SinarGaib, session.DashCharges >= 1f, 0f);
        DrawBtn(TouchButton.Slide, Loc.Pick("SAPU", "SLIDE"), MythpunkUiSystem.SinarGaib, session.Grounded, 0f);
        DrawBtn(TouchButton.Parry, Loc.Pick("TANGKIS", "PARRY"), MythpunkUiSystem.KuninganPusaka, session.ParryCooldown <= 0f, session.ParryCooldown);
        DrawBtn(TouchButton.Grapple, Loc.Pick("RANTAI", "HOOK"), MythpunkUiSystem.SinarGaib, true, 0f);
        DrawBtn(TouchButton.Glory, "GLORY", MythpunkUiSystem.KuninganPusaka, gloryReady, 0f, pulse: gloryReady);
        DrawBtn(TouchButton.Capture, Loc.Pick("ROH", "SPIRIT"), MythpunkUiSystem.GiokSakti, captureReady, 0f, pulse: captureReady);
        DrawBtn(TouchButton.Khodam1, "K1", MythpunkUiSystem.BaraNaga, session.KhodamCooldown1 <= 0f, session.KhodamCooldown1);
        DrawBtn(TouchButton.Khodam2, "K2", MythpunkUiSystem.BaraNaga, session.KhodamCooldown2 <= 0f, session.KhodamCooldown2);
        DrawBtn(TouchButton.Pause, "II", MythpunkUiSystem.LontarPucat, true, 0f);
    }

    private void DrawBtn(TouchButton b, string label, Color accent, bool ready, float cooldown, bool pulse = false)
    {
        Vector2 c = _btnCenter[(int)b];
        float r = _btnRadius[(int)b];
        bool held = _held[(int)b];
        byte fillA = (byte)(held ? 150 : 78);
        if (pulse)
        {
            float k = 0.5f + 0.5f * MathF.Sin((float)Raylib.GetTime() * 10f);
            Raylib.DrawCircleV(c, r + 6f + 6f * k, new Color(accent.R, accent.G, accent.B, (byte)(60 + 60 * k)));
        }
        Raylib.DrawCircleV(c, r, new Color((byte)10, (byte)12, (byte)20, fillA));
        Color ring = ready ? accent : new Color((byte)120, (byte)120, (byte)130, (byte)140);
        Raylib.DrawRing(c, r - 3f, r, 0f, 360f, 40, new Color(ring.R, ring.G, ring.B, (byte)(ready ? 210 : 120)));
        if (held) Raylib.DrawCircleV(c, r - 4f, new Color(accent.R, accent.G, accent.B, (byte)70));

        string text = cooldown > 0.05f ? $"{cooldown:F0}" : label;
        float fs = MathF.Max(12f, r * (b == TouchButton.Fire ? 0.36f : 0.40f));
        Vector2 sz = Raylib.MeasureTextEx(_assets.FontDisplay, text, fs, 1f);
        Color tc = ready ? MythpunkUiSystem.LontarPucat : new Color((byte)160, (byte)160, (byte)168, (byte)170);
        Raylib.DrawTextEx(_assets.FontDisplay, text, c - sz * 0.5f, fs, 1f, tc);
    }
}
