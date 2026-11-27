// Single-file .NET 10 POSIX-preserving tar.gz packager
// Usage: dotnet run installer/pack-targz.cs -- <sourceDir> <outputTarGz> [execName1;execName2;...]
using System.Formats.Tar;
using System.IO.Compression;

if (args.Length < 2)
{
    Console.Error.WriteLine("Usage: pack-targz <sourceDir> <outputTarGz> [execNamesSemicolonSeparated]");
    return 1;
}

string sourceDir = Path.GetFullPath(args[0]);
string outFile = Path.GetFullPath(args[1]);
var execNames = new HashSet<string>(
    (args.Length >= 3 ? args[2] : "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries),
    StringComparer.Ordinal);

Directory.CreateDirectory(Path.GetDirectoryName(outFile)!);
if (File.Exists(outFile)) File.Delete(outFile);

const UnixFileMode ModeDir = UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute
                           | UnixFileMode.GroupRead | UnixFileMode.GroupExecute
                           | UnixFileMode.OtherRead | UnixFileMode.OtherExecute;
const UnixFileMode ModeExec = ModeDir;
const UnixFileMode ModeFile = UnixFileMode.UserRead | UnixFileMode.UserWrite
                            | UnixFileMode.GroupRead | UnixFileMode.OtherRead;

using var fs = File.Create(outFile);
using var gz = new GZipStream(fs, CompressionLevel.Optimal);
using var tar = new TarWriter(gz, TarEntryFormat.Pax, leaveOpen: false);

var allEntries = Directory.EnumerateFileSystemEntries(sourceDir, "*", SearchOption.AllDirectories)
    .OrderBy(p => p, StringComparer.Ordinal);

foreach (string fullPath in allEntries)
{
    string rel = Path.GetRelativePath(sourceDir, fullPath).Replace('\\', '/');
    if (Directory.Exists(fullPath))
    {
        var dirEntry = new PaxTarEntry(TarEntryType.Directory, rel.EndsWith('/') ? rel : rel + "/")
        {
            Mode = ModeDir
        };
        tar.WriteEntry(dirEntry);
        continue;
    }

    string fileName = Path.GetFileName(fullPath);
    string ext = Path.GetExtension(fullPath);
    bool isTextScript = ext.Equals(".sh", StringComparison.OrdinalIgnoreCase)
                     || ext.Equals(".command", StringComparison.OrdinalIgnoreCase)
                     || ext.Equals(".desktop", StringComparison.OrdinalIgnoreCase)
                     || ext.Equals(".plist", StringComparison.OrdinalIgnoreCase);
    bool isExecutable = isTextScript && !ext.Equals(".desktop", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".plist", StringComparison.OrdinalIgnoreCase)
                     || execNames.Contains(fileName);

    var fileEntry = new PaxTarEntry(TarEntryType.RegularFile, rel)
    {
        Mode = isExecutable ? ModeExec : ModeFile
    };

    if (isTextScript)
    {
        // Normalize CRLF -> LF for clean Linux/macOS execution
        string text = File.ReadAllText(fullPath).Replace("\r\n", "\n");
        byte[] bytes = System.Text.Encoding.UTF8.GetBytes(text);
        using var ms = new MemoryStream(bytes);
        fileEntry.DataStream = ms;
        tar.WriteEntry(fileEntry);
    }
    else
    {
        using var data = File.OpenRead(fullPath);
        fileEntry.DataStream = data;
        tar.WriteEntry(fileEntry);
    }
}

Console.WriteLine($"[OK] Packed POSIX tar.gz: {outFile} ({new FileInfo(outFile).Length / (1024.0 * 1024.0):F2} MB)");
return 0;
