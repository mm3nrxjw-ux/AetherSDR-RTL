using System.IO.Compression;

namespace AetherSdr.Core.Diagnostics;

public static class DiagnosticsBundle
{
    public static string Create(
        string outputDirectory,
        IReadOnlyDictionary<string, string> textFiles,
        IEnumerable<string>? existingFiles = null)
    {
        Directory.CreateDirectory(outputDirectory);
        var baseName = $"AetherSDR-diagnostics-{DateTime.Now:yyyyMMdd_HHmmss}";
        var path = Path.Combine(outputDirectory, baseName + ".zip");
        var suffix = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(outputDirectory, $"{baseName}_{suffix++}.zip");
        }

        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        var entryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in textFiles)
        {
            var entry = archive.CreateEntry(pair.Key);
            entryNames.Add(pair.Key);
            using var writer = new StreamWriter(entry.Open());
            writer.Write(pair.Value);
        }

        if (existingFiles != null)
        {
            foreach (var file in existingFiles)
            {
                if (!File.Exists(file)) continue;
                var entryName = Path.GetFileName(file);
                if (!entryNames.Add(entryName)) continue;
                archive.CreateEntryFromFile(file, entryName);
            }
        }

        return path;
    }
}
