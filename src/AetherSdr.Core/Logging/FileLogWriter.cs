using System.Text;

namespace AetherSdr.Core.Logging;

public sealed class FileLogWriter
{
    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);
    private readonly object _gate = new();
    private readonly string _directory;
    private readonly string _fileName;
    private readonly long _maxBytes;
    private readonly int _maxFiles;
    private readonly Func<DateTimeOffset> _clock;
    private LogLevel _minimumLevel;

    public FileLogWriter(
        string directory,
        LogLevel minimumLevel,
        int rotationSizeMb,
        int maxFiles,
        string fileName = "aether.log",
        Func<DateTimeOffset>? clock = null)
    {
        if (string.IsNullOrWhiteSpace(directory)) throw new ArgumentException("Log directory is required.", nameof(directory));
        if (string.IsNullOrWhiteSpace(fileName)) throw new ArgumentException("Log file name is required.", nameof(fileName));
        _directory = directory;
        _fileName = fileName;
        _minimumLevel = LogPolicy.NormalizeLevel(minimumLevel);
        _maxBytes = (long)LogPolicy.NormalizeRotationSizeMb(rotationSizeMb) * 1024L * 1024L;
        _maxFiles = LogPolicy.NormalizeMaxFiles(maxFiles);
        _clock = clock ?? (() => DateTimeOffset.Now);
    }

    public string DirectoryPath => _directory;

    public string LogFilePath => Path.Combine(_directory, _fileName);

    public long MaxBytes => _maxBytes;

    public int MaxFiles => _maxFiles;

    public LogLevel MinimumLevel => _minimumLevel;

    public void SetMinimumLevel(LogLevel level)
    {
        lock (_gate)
        {
            _minimumLevel = LogPolicy.NormalizeLevel(level);
        }
    }

    public string ArchivePath(int index) => Path.Combine(_directory, string.Create(
        System.Globalization.CultureInfo.InvariantCulture, $"{_fileName}.{index}"));

    public bool Write(LogLevel level, string message, Exception? exception = null)
    {
        level = LogPolicy.NormalizeLevel(level);
        lock (_gate)
        {
            if (!LogPolicy.ShouldLog(_minimumLevel, level)) return false;
            try
            {
                Directory.CreateDirectory(_directory);
                var line = LogPolicy.FormatLine(_clock(), level, message ?? string.Empty, exception) + Environment.NewLine;
                var bytes = Utf8NoBom.GetByteCount(line);
                var current = LogFilePath;
                if (File.Exists(current))
                {
                    var length = new FileInfo(current).Length;
                    if (length > 0 && length + bytes > _maxBytes) Rotate();
                }

                File.AppendAllText(current, line, Utf8NoBom);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    public IReadOnlyList<string> GetExistingFiles()
    {
        lock (_gate)
        {
            var files = new List<string>();
            if (File.Exists(LogFilePath)) files.Add(LogFilePath);
            for (var i = 1; i < _maxFiles; i++)
            {
                var archive = ArchivePath(i);
                if (File.Exists(archive)) files.Add(archive);
            }

            return files;
        }
    }

    private void Rotate()
    {
        var current = LogFilePath;
        var oldest = ArchivePath(_maxFiles - 1);
        if (File.Exists(oldest)) File.Delete(oldest);
        for (var i = _maxFiles - 2; i >= 1; i--)
        {
            var source = ArchivePath(i);
            if (!File.Exists(source)) continue;
            var destination = ArchivePath(i + 1);
            if (File.Exists(destination)) File.Delete(destination);
            File.Move(source, destination);
        }

        var first = ArchivePath(1);
        if (File.Exists(first)) File.Delete(first);
        if (File.Exists(current)) File.Move(current, first);
    }
}
