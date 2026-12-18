using System.Numerics;
using Raylib_cs;

namespace SiPitung.Game.Platform;

/// <summary>
/// Platform-neutral combat input snapshot. Desktop reads keyboard + mouse (the original DOOM-style bindings);
/// Android/touch builds read the on-screen <see cref="TouchControls"/> instead, so the gameplay code in
/// <c>CombatSession</c> never talks to a specific device directly.
/// </summary>
public static class GameInput
{
    /// <summary>True when the on-screen touch controls drive combat (Android / touch-only devices).</summary>
    public static bool TouchMode { get; set; }

    private static readonly System.Text.RegularExpressions.Regex s_keyHint =
        new(@"\s*\[[A-Z0-9/ ]{1,9}\]\s*", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>Strips keyboard hints such as "[Q] " from UI text on touch devices (on-screen buttons replace them).</summary>
    public static string Hint(string text) => TouchMode ? s_keyHint.Replace(text, " ").Replace(" )", ")").Trim() : text;

    /// <summary>Optional touch controls instance (only created on touch platforms).</summary>
    public static TouchControls? Touch { get; set; }

    /// <summary>Camera look delta in screen pixels (mouse delta or touch drag).</summary>
    public static Vector2 LookDelta
    {
        get
        {
            Vector2 d = TouchMode ? Vector2.Zero : Raylib.GetMouseDelta();
            if (Touch is not null) d += Touch.LookDelta;
            return d;
        }
    }

    /// <summary>Movement axis: X = strafe right, Y = forward. Keyboard is digital, joystick is analog.</summary>
    public static Vector2 MoveAxis
    {
        get
        {
            Vector2 axis = Vector2.Zero;
            if (!TouchMode || HasKeyboardActivity())
            {
                if (Raylib.IsKeyDown(KeyboardKey.W)) axis.Y += 1f;
                if (Raylib.IsKeyDown(KeyboardKey.S)) axis.Y -= 1f;
                if (Raylib.IsKeyDown(KeyboardKey.D)) axis.X += 1f;
                if (Raylib.IsKeyDown(KeyboardKey.A)) axis.X -= 1f;
            }
            if (Touch is not null) axis += Touch.MoveAxis;
            float len = axis.Length();
            return len > 1f ? axis / len : axis;
        }
    }

    public static bool JumpPressed => Key(KeyboardKey.Space) || Btn(TouchButton.Jump);
    public static bool DashPressed => Key(KeyboardKey.LeftShift) || Btn(TouchButton.Dash);
    public static bool SlidePressed => Key(KeyboardKey.LeftControl) || Key(KeyboardKey.C) || Btn(TouchButton.Slide);
    public static bool ParryPressed => Key(KeyboardKey.Q) || Btn(TouchButton.Parry);
    public static bool GrapplePressed => Key(KeyboardKey.F) || Btn(TouchButton.Grapple);
    public static bool GloryPressed => Key(KeyboardKey.G) || Key(KeyboardKey.V) || Btn(TouchButton.Glory);
    public static bool CapturePressed => Key(KeyboardKey.E) || Btn(TouchButton.Capture);
    public static bool Khodam1Pressed => Key(KeyboardKey.Z) || Btn(TouchButton.Khodam1);
    public static bool Khodam2Pressed => Key(KeyboardKey.X) || Btn(TouchButton.Khodam2);
    public static bool AltFirePressed => (!TouchMode && Raylib.IsMouseButtonPressed(MouseButton.Right)) || Btn(TouchButton.AltFire);
    public static bool FireHeld => (!TouchMode && Raylib.IsMouseButtonDown(MouseButton.Left)) || (Touch?.IsHeld(TouchButton.Fire) ?? false);

    /// <summary>Escape on desktop; the Android back button or on-screen pause button on touch devices.</summary>
    public static bool PausePressed => Raylib.IsKeyPressed(KeyboardKey.Escape) || Raylib.IsKeyPressed(KeyboardKey.Back) || Btn(TouchButton.Pause);

    /// <summary>Desktop: hold TAB / middle mouse. Touch: toggled by tapping the weapon panel.</summary>
    public static bool WeaponWheelWanted => TouchMode
        ? (Touch?.WheelOpen ?? false)
        : Raylib.IsKeyDown(KeyboardKey.Tab) || Raylib.IsMouseButtonDown(MouseButton.Middle);

    /// <summary>Pointer used to pick a weapon on the radial wheel.</summary>
    public static Vector2 WheelPointer(Vector2 wheelCenter) => TouchMode
        ? (Touch?.WheelPointer ?? wheelCenter)
        : Raylib.GetMousePosition();

    /// <summary>Weapon slot 0-8 selected this frame, or -1.</summary>
    public static int WeaponSlotPressed()
    {
        for (int k = 0; k < 9; k++)
        {
            if (Raylib.IsKeyPressed((KeyboardKey)((int)KeyboardKey.One + k)))
                return k;
        }
        return -1;
    }

    public static float WeaponScroll => TouchMode ? 0f : Raylib.GetMouseWheelMove();

    private static bool Key(KeyboardKey key) => Raylib.IsKeyPressed(key);
    private static bool Btn(TouchButton b) => Touch?.WasPressed(b) ?? false;

    // A Bluetooth keyboard attached to a tablet still works in touch mode.
    private static bool HasKeyboardActivity() =>
        Raylib.IsKeyDown(KeyboardKey.W) || Raylib.IsKeyDown(KeyboardKey.A) ||
        Raylib.IsKeyDown(KeyboardKey.S) || Raylib.IsKeyDown(KeyboardKey.D);
}
