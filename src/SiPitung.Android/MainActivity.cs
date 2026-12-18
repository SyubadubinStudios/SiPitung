using System.Runtime.InteropServices;
using Android.App;
using Android.Content.PM;
using Android.OS;
using Android.Runtime;
using Android.Views;
using SiPitung.Game;
using AndroidLog = Android.Util.Log;

namespace SiPitung.Android;

/// <summary>
/// Si Pitung: Legends of Batavia — Android entry point.
/// Created by Ariana Mischa Fadhila from Syubadubin Studios.
///
/// A <see cref="NativeActivity"/> loads libraylib.so (raylib 5.5 + native_app_glue). The glue thread calls
/// C <c>main()</c> (installer/android/native/sipitung_android_shim.c), which jumps into <see cref="RunGame"/>
/// and runs the shared .NET game loop with the GLES 3.0 context owned by raylib.
/// </summary>
[Activity(
    Label = "@string/app_name",
    MainLauncher = true,
    Exported = true,
    Theme = "@style/SiPitungTheme",
    Icon = "@mipmap/ic_launcher",
    RoundIcon = "@mipmap/ic_launcher_round",
    ScreenOrientation = ScreenOrientation.SensorLandscape,
    LaunchMode = LaunchMode.SingleTask,
    ResizeableActivity = false,
    ConfigurationChanges = ConfigChanges.Orientation | ConfigChanges.ScreenSize | ConfigChanges.SmallestScreenSize |
                           ConfigChanges.ScreenLayout | ConfigChanges.Keyboard | ConfigChanges.KeyboardHidden |
                           ConfigChanges.Navigation | ConfigChanges.UiMode | ConfigChanges.Density | ConfigChanges.Locale |
                           ConfigChanges.LayoutDirection)]
[MetaData("android.app.lib_name", Value = "raylib")]
public sealed class MainActivity : NativeActivity
{
    private const string Tag = "SiPitung";

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate int ManagedMainCallback();

    // Rooted for the lifetime of the process: native code holds the thunk pointer.
    private static ManagedMainCallback? s_mainCallback;
    private static bool s_registered;

    private static string s_filesDir = "";
    private static int s_logicalWidth = 1280;
    private static int s_logicalHeight = 800;
    private static bool s_preferEnglish;
    private static global::Android.Content.Res.AssetManager? s_assets;
    private static long s_packageVersion;

    [DllImport("raylib", CallingConvention = CallingConvention.Cdecl)]
    private static extern void SiPitung_RegisterMain(IntPtr callback);

    [DllImport("log", EntryPoint = "__android_log_write", CharSet = CharSet.Ansi)]
    private static extern int AndroidLogWrite(int priority, string tag, string text);

    /// <summary>JNI-free logcat logging, safe on any thread.</summary>
    internal static void NativeLog(string message, bool error = false) => AndroidLogWrite(error ? 6 : 4, Tag, message);

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        s_filesDir = FilesDir!.AbsolutePath;
        s_assets = Assets;
        s_preferEnglish = !string.Equals(Java.Util.Locale.Default.Language, "in", StringComparison.OrdinalIgnoreCase)
                          && !string.Equals(Java.Util.Locale.Default.Language, "id", StringComparison.OrdinalIgnoreCase);
        s_packageVersion = GetPackageVersionCode();
        ComputeLogicalResolution();

        if (!s_registered)
        {
            s_mainCallback = RunGame;
            SiPitung_RegisterMain(Marshal.GetFunctionPointerForDelegate(s_mainCallback));
            s_registered = true;
        }

        Window?.AddFlags(WindowManagerFlags.KeepScreenOn | WindowManagerFlags.Fullscreen);
        if (Build.VERSION.SdkInt >= BuildVersionCodes.P && Window?.Attributes is { } attrs)
        {
            attrs.LayoutInDisplayCutoutMode = LayoutInDisplayCutoutMode.ShortEdges;
            Window.Attributes = attrs;
        }

        base.OnCreate(savedInstanceState);
        ApplyImmersiveMode();
    }

    public override void OnWindowFocusChanged(bool hasFocus)
    {
        base.OnWindowFocusChanged(hasFocus);
        if (hasFocus) ApplyImmersiveMode();
    }

    protected override void OnDestroy()
    {
        base.OnDestroy();
        // raylib/.NET hold process-wide state (GL context, audio device, statics):
        // start each launch in a fresh process, like most NativeActivity games.
        if (IsFinishing)
            global::Android.OS.Process.KillProcess(global::Android.OS.Process.MyPid());
    }

    private void ApplyImmersiveMode()
    {
        if (Window?.DecorView is not { } decor) return;
#pragma warning disable CS0618 // SystemUiVisibility is the API 24-29 path; WindowInsetsController below covers API 30+
        decor.SystemUiVisibility = (StatusBarVisibility)(SystemUiFlags.ImmersiveSticky | SystemUiFlags.Fullscreen |
            SystemUiFlags.HideNavigation | SystemUiFlags.LayoutFullscreen | SystemUiFlags.LayoutHideNavigation |
            SystemUiFlags.LayoutStable);
#pragma warning restore CS0618
        if (Build.VERSION.SdkInt >= BuildVersionCodes.R && Window.InsetsController is { } ic)
        {
            ic.Hide(WindowInsets.Type.SystemBars());
            ic.SystemBarsBehavior = (int)WindowInsetsControllerBehavior.ShowTransientBarsBySwipe;
        }
    }

    /// <summary>
    /// Renders at a ~1280-wide logical resolution (the HUD's design size) and lets the hardware
    /// compositor upscale to the native panel: crisp UI, cooler GPU, longer battery.
    /// </summary>
    private void ComputeLogicalResolution()
    {
        var metrics = new global::Android.Util.DisplayMetrics();
#pragma warning disable CS0618
        WindowManager?.DefaultDisplay?.GetRealMetrics(metrics);
#pragma warning restore CS0618
        int w = Math.Max(metrics.WidthPixels, metrics.HeightPixels);
        int h = Math.Min(metrics.WidthPixels, metrics.HeightPixels);
        if (w <= 0 || h <= 0) { w = 1920; h = 1080; }

        float aspect = (float)w / h;
        int logicalW = Math.Max(1280, (int)MathF.Round(720f * aspect));
        int logicalH = (int)MathF.Round(logicalW / aspect);
        if (logicalW > w) { logicalW = w; logicalH = h; }
        s_logicalWidth = logicalW;
        s_logicalHeight = logicalH;
        AndroidLog.Info(Tag, $"Display {w}x{h} -> logical render {logicalW}x{logicalH}");
    }

    private long GetPackageVersionCode()
    {
        try
        {
            var info = PackageManager!.GetPackageInfo(PackageName!, 0)!;
            return Build.VERSION.SdkInt >= BuildVersionCodes.P ? info.LongVersionCode : info.VersionCode;
        }
        catch
        {
            return 0;
        }
    }

    /// <summary>Executes on raylib's native activity thread.</summary>
    private static int RunGame()
    {
        NativeLog("Managed RunGame() started");
        try
        {
            string dataRoot = Path.Combine(s_filesDir, "userdata");
            string assetRoot = Path.Combine(s_filesDir, "gamedata");
            // Device language only seeds the very first launch; afterwards the in-game ID/EN toggle wins.
            bool firstLaunch = !File.Exists(Path.Combine(dataRoot, "saves", "sipitung_profile.db"));
            var args = s_preferEnglish && firstLaunch ? new[] { "--en" } : Array.Empty<string>();

            return Program.Run(new GameLaunchOptions
            {
                Args = args,
                AssetRoot = assetRoot,
                DataRoot = dataRoot,
                LogicalWidth = s_logicalWidth,
                LogicalHeight = s_logicalHeight,
                TouchControls = true,
                TargetFps = 60,
                Trace = msg => NativeLog(msg),
                PrepareAssetsWithWindow = () => AssetUnpacker.EnsureUnpacked(s_assets!, "gamedata", assetRoot, s_packageVersion),
            });
        }
        catch (Exception ex)
        {
            NativeLog("Fatal error in game loop: " + ex, error: true);
            return 1;
        }
    }
}
