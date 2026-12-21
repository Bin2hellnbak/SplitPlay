using System.IO.Compression;
using Velopack.Locators;

namespace SplitPlay;

// Portable ZIPs lack the installed package that Velopack needs as a delta base.
// Recreate it once from the release's file list, never from a directory scan.
internal static class PortableCache
{
    internal static bool Prepare(string version, CancellationToken token)
    {
        var root = Directory.GetParent(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory))!.FullName;
        var seed = Path.Combine(root, $"SplitPlay-{version}.seed");
        var packages = VelopackLocator.Current.PackagesDir!;
        if (!File.Exists(seed)) return false;
        Directory.CreateDirectory(packages);
        var target = Path.Combine(packages, $"SplitPlay-{version}-full.nupkg");
        if (File.Exists(target)) return false;
        var temp = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var index = ZipFile.OpenRead(seed))
            using (var package = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (var entry in index.Entries)
                {
                    token.ThrowIfCancellationRequested();
                    string name = entry.FullName;
                    if (name.Contains(':') || name.Contains('\\') ||
                        name.Split('/').Any(p => p is "" or "." or ".." || p.EndsWith(' ') || p.EndsWith('.')))
                        throw new InvalidDataException("Invalid portable file list.");
                    using var input = name switch
                    {
                        "lib/app/Squirrel.exe" => File.OpenRead(Path.Combine(root, "Update.exe")),
                        "lib/app/SplitPlay_ExecutionStub.exe" => File.OpenRead(Path.Combine(root, "SplitPlay.exe")),
                        _ when name.StartsWith("lib/app/", StringComparison.Ordinal) =>
                            File.OpenRead(Path.Combine(AppContext.BaseDirectory, name[8..])),
                        _ => entry.Open()
                    };
                    using var output = package.CreateEntry(name, CompressionLevel.Fastest).Open();
                    input.CopyTo(output);
                }
            }
            File.Move(temp, target);
            return true;
        }
        finally { File.Delete(temp); }
    }
}
