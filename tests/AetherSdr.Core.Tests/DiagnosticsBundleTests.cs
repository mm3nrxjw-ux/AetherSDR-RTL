using System.IO.Compression;
using AetherSdr.Core.Diagnostics;

namespace AetherSdr.Core.Tests;

public class DiagnosticsBundleTests
{
    [Fact]
    public void Create_WritesTextAndExistingFilesIntoZip()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"aethersdr-diag-{Guid.NewGuid():N}");
        var extra = Path.Combine(Path.GetTempPath(), $"aethersdr-extra-{Guid.NewGuid():N}.log");
        try
        {
            File.WriteAllText(extra, "crash details");
            var path = DiagnosticsBundle.Create(
                directory,
                new Dictionary<string, string>
                {
                    ["app-info.txt"] = "version 1.0.0",
                    ["status.json"] = "{\"IsRunning\":true}",
                },
                new[] { extra });

            Assert.True(File.Exists(path));
            using var archive = ZipFile.OpenRead(path);
            Assert.NotNull(archive.GetEntry("app-info.txt"));
            Assert.NotNull(archive.GetEntry("status.json"));
            Assert.NotNull(archive.GetEntry(Path.GetFileName(extra)));
            using var reader = new StreamReader(archive.GetEntry("app-info.txt")!.Open());
            Assert.Equal("version 1.0.0", reader.ReadToEnd());
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
            if (File.Exists(extra)) File.Delete(extra);
        }
    }
}
