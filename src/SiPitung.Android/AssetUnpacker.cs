using System.Numerics;
using Raylib_cs;
using AssetManager = Android.Content.Res.AssetManager;

namespace SiPitung.Android;

/// <summary>
/// Copies the game content packed in the APK/AAB (assets/gamedata/**) to the app's private storage
/// once per installed version, so the shared desktop code can keep using ordinary file paths
/// (System.IO, LiteDB, raylib loaders). Shows a branded progress screen while unpacking.
/// </summary>
internal static class AssetUnpacker
{
    private const string StampFile = ".unpacked_version";

    public static bool EnsureUnpacked(AssetManager assets, string apkFolder, string targetDir, long packageVersion)
    {
        string stampPath = Path.Combine(targetDir, StampFile);
        string stamp = packageVersion.ToString(System.Globalization.CultureInfo.InvariantCulture);
        try
        {
            if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stamp)
                return true;

            var files = new List<string>();
            CollectFiles(assets, apkFolder, files);
            if (files.Count == 0)
            {
                MainActivity.NativeLog(error: true, message: "No packaged game data found in APK assets/" + apkFolder);
                return false;
            }

            if (Directory.Exists(targetDir))
                Directory.Delete(targetDir, recursive: true);
            Directory.CreateDirectory(targetDir);

            byte[] buffer = new byte[256 * 1024];
            for (int i = 0; i < files.Count; i++)
            {
                string assetPath = files[i];
                string rel = assetPath.Substring(apkFolder.Length + 1);
                string dest = Path.Combine(targetDir, rel.Replace('/', Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);

                using (Stream input = assets.Open(assetPath))
                using (var output = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None, buffer.Length))
                {
                    int read;
                    while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                        output.Write(buffer, 0, read);
                }

                DrawProgress((i + 1) / (float)files.Count, rel);
            }

            File.WriteAllText(stampPath, stamp);
            MainActivity.NativeLog($"Unpacked {files.Count} game data files to {targetDir}");
            return true;
        }
        catch (Exception ex)
        {
            MainActivity.NativeLog(error: true, message: "Failed to unpack game data: " + ex);
            return false;
        }
    }

    private static void CollectFiles(AssetManager assets, string path, List<string> into)
    {
        string[]? entries = assets.List(path);
        if (entries is null || entries.Length == 0)
        {
            // AssetManager.List returns empty for files.
            into.Add(path);
            return;
        }
        foreach (string e in entries)
            CollectFiles(assets, path + "/" + e, into);
    }

    private static void DrawProgress(float progress, string currentFile)
    {
        if (Raylib.WindowShouldClose()) return;
        int sw = Raylib.GetScreenWidth();
        int sh = Raylib.GetScreenHeight();
        Color brass = new(226, 168, 62, 255);
        Color cyan = new(28, 229, 208, 255);
        Color parchment = new(243, 236, 224, 255);

        Raylib.BeginDrawing();
        Raylib.ClearBackground(new Color(8, 9, 13, 255));

        const string title = "SI PITUNG: LEGENDS OF BATAVIA";
        int titleSize = 40;
        int tw = Raylib.MeasureText(title, titleSize);
        Raylib.DrawText(title, (sw - tw) / 2, (int)(sh * 0.36f), titleSize, brass);

        string sub = "Menyiapkan pusaka Nusantara... / Preparing ancestral relics...";
        int sw2 = Raylib.MeasureText(sub, 20);
        Raylib.DrawText(sub, (sw - sw2) / 2, (int)(sh * 0.36f) + 58, 20, parchment);

        float barW = sw * 0.56f;
        Rectangle bar = new((sw - barW) * 0.5f, sh * 0.56f, barW, 18f);
        Raylib.DrawRectangleRounded(bar, 0.8f, 8, new Color(255, 255, 255, 28));
        Raylib.DrawRectangleRounded(new Rectangle(bar.X, bar.Y, MathF.Max(18f, bar.Width * progress), bar.Height), 0.8f, 8, cyan);
        Raylib.DrawRectangleRoundedLinesEx(bar, 0.8f, 8, 1.5f, brass);

        string pct = $"{(int)(progress * 100f)}%   {currentFile}";
        Raylib.DrawText(pct, (int)bar.X, (int)(bar.Y + 30f), 18, new Color(155, 161, 176, 255));

        const string credit = "Syubadubin Studios  •  Ariana Mischa Fadhila";
        int cw = Raylib.MeasureText(credit, 16);
        Raylib.DrawText(credit, (sw - cw) / 2, sh - 48, 16, new Color(155, 161, 176, 200));
        Raylib.EndDrawing();
    }
}
