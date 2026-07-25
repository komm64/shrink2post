using System.Text;
using System.Text.RegularExpressions;

namespace Shrink2Post.Core;

internal sealed partial class OutputCache
{
    internal const string MarkerFileName = ".shrink2post-cache";
    private const string LockFileName = ".shrink2post-cache.lock";
    private const string MarkerPrefix =
        "Shrink2Post output cache\r\n"
        + "owner=komm64\r\n"
        + "schema=1\r\n"
        + "id=";
    private readonly string _rootPath;
    private readonly string _safetyAnchorPath;
    private readonly object _initializationLock = new();

    public static OutputCache Default { get; } = CreateDefault();

    internal OutputCache(string rootPath, string safetyAnchorPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(safetyAnchorPath);

        _rootPath = NormalizeDirectory(rootPath);
        _safetyAnchorPath = NormalizeDirectory(safetyAnchorPath);
        ValidateLocation();
    }

    public string RootPath => _rootPath;

    public IDisposable AcquireUsageLease()
    {
        EnsureCreated();
        try
        {
            return new FileStream(
                LockPath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException(
                "The Shrink2Post output cache is being cleared. Try again.",
                exception);
        }
    }

    public string CreateOutputPath(string inputPath, string suffix)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
        if (!SafeSuffix().IsMatch(suffix))
        {
            throw new ArgumentException(
                "The output suffix contains unsupported characters.",
                nameof(suffix));
        }

        EnsureCreated();
        string baseName = SanitizeBaseName(Path.GetFileNameWithoutExtension(inputPath));
        string cacheId = ValidateOwnershipMarker();
        while (true)
        {
            string fileId = Guid.NewGuid().ToString("N")[..8];
            string fileName =
                $"{baseName}.{suffix}.s2p-{cacheId}-{fileId}.mp4";
            string candidate = Path.Combine(_rootPath, fileName);
            if (!File.Exists(candidate) && !Directory.Exists(candidate))
            {
                return candidate;
            }
        }
    }

    public CacheClearResult Clear()
    {
        EnsureCreated();

        FileStream clearLease;
        try
        {
            clearLease = new FileStream(
                LockPath,
                FileMode.Open,
                FileAccess.ReadWrite,
                FileShare.None);
        }
        catch (IOException exception)
        {
            throw new InvalidOperationException(
                "The cache is in use by a video operation. Try again after it finishes.",
                exception);
        }

        using (clearLease)
        {
            ValidateDirectoryChain();
            string cacheId = ValidateOwnershipMarker();

            var generatedFiles = new List<FileInfo>();
            foreach (string entryPath in Directory.EnumerateFileSystemEntries(
                         _rootPath,
                         "*",
                         SearchOption.TopDirectoryOnly))
            {
                string entryName = Path.GetFileName(entryPath);
                if (entryName.Equals(MarkerFileName, StringComparison.Ordinal)
                    || entryName.Equals(LockFileName, StringComparison.Ordinal))
                {
                    ValidateControlFile(entryPath);
                    continue;
                }

                if (Directory.Exists(entryPath)
                    || HasReparsePoint(entryPath)
                    || !IsGeneratedFilePath(entryPath, cacheId))
                {
                    throw new InvalidOperationException(
                        "Cache clearing was stopped because the cache contains an "
                        + $"unrecognized entry: {entryName}");
                }

                generatedFiles.Add(new FileInfo(entryPath));
            }

            long bytes = generatedFiles.Sum(file => file.Length);
            foreach (FileInfo generatedFile in generatedFiles)
            {
                if (HasReparsePoint(generatedFile.FullName)
                    || !IsGeneratedFilePath(generatedFile.FullName, cacheId))
                {
                    throw new InvalidOperationException(
                        "Cache clearing was stopped because a cache entry changed "
                        + "during validation.");
                }

                generatedFile.Delete();
            }

            return new CacheClearResult(generatedFiles.Count, bytes);
        }
    }

    public void TryDeleteGeneratedFile(string path)
    {
        try
        {
            EnsureCreated();
            string cacheId = ValidateOwnershipMarker();
            if (File.Exists(path)
                && !HasReparsePoint(path)
                && IsGeneratedFilePath(path, cacheId))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
            // Preserve the original processing failure.
        }
        catch (UnauthorizedAccessException)
        {
            // Preserve the original processing failure.
        }
        catch (InvalidOperationException)
        {
            // Refuse an unsafe deletion and preserve the original failure.
        }
    }

    public void EnsureCreated()
    {
        lock (_initializationLock)
        {
            ValidateLocation();
            bool rootExisted = Directory.Exists(_rootPath);
            if (!rootExisted)
            {
                Directory.CreateDirectory(_rootPath);
            }

            ValidateDirectoryChain();
            EnsureOwnershipMarker(rootExisted);
            EnsureLockFile();
        }
    }

    private static OutputCache CreateDefault()
    {
        string localAppData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData);
        if (string.IsNullOrWhiteSpace(localAppData))
        {
            throw new InvalidOperationException(
                "Windows did not provide a local application-data directory.");
        }

        return new OutputCache(
            Path.Combine(localAppData, "komm64", "Shrink2Post", "Cache"),
            localAppData);
    }

    private void ValidateLocation()
    {
        string anchorPrefix = _safetyAnchorPath
            + Path.DirectorySeparatorChar;
        if (_rootPath.Equals(_safetyAnchorPath, StringComparison.OrdinalIgnoreCase)
            || !_rootPath.StartsWith(
                anchorPrefix,
                StringComparison.OrdinalIgnoreCase)
            || Path.GetPathRoot(_rootPath)?.Equals(
                _rootPath,
                StringComparison.OrdinalIgnoreCase) == true)
        {
            throw new InvalidOperationException(
                "The Shrink2Post cache path failed its safety boundary check.");
        }

        string relativePath = Path.GetRelativePath(_safetyAnchorPath, _rootPath);
        if (relativePath.Split(
                Path.DirectorySeparatorChar,
                StringSplitOptions.RemoveEmptyEntries).Length < 3)
        {
            throw new InvalidOperationException(
                "The Shrink2Post cache path is not sufficiently isolated.");
        }
    }

    private void ValidateDirectoryChain()
    {
        var current = new DirectoryInfo(_rootPath);
        var anchor = new DirectoryInfo(_safetyAnchorPath);

        while (true)
        {
            if (!current.Exists)
            {
                throw new InvalidOperationException(
                    "The Shrink2Post cache directory disappeared.");
            }

            if ((current.Attributes & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException(
                    "The Shrink2Post cache path contains a link or junction.");
            }

            if (current.FullName.Equals(
                    anchor.FullName,
                    StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            current = current.Parent
                ?? throw new InvalidOperationException(
                    "The Shrink2Post cache path escaped its safety boundary.");
        }
    }

    private void EnsureOwnershipMarker(bool rootExisted)
    {
        if (File.Exists(MarkerPath))
        {
            _ = ValidateOwnershipMarker();
            return;
        }

        if (Directory.Exists(MarkerPath))
        {
            throw new InvalidOperationException(
                "The Shrink2Post cache ownership marker is not a file.");
        }

        if (rootExisted
            && Directory.EnumerateFileSystemEntries(_rootPath).Any())
        {
            throw new InvalidOperationException(
                "The cache directory already exists without a valid Shrink2Post "
                + "ownership marker. Its contents were left untouched.");
        }

        try
        {
            string cacheId = Guid.NewGuid().ToString("N");
            using var marker = new FileStream(
                MarkerPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.Read);
            using var writer = new StreamWriter(
                marker,
                new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            writer.Write($"{MarkerPrefix}{cacheId}\r\n");
        }
        catch (IOException) when (File.Exists(MarkerPath))
        {
            // Another Shrink2Post process created it first.
        }

        SetHidden(MarkerPath);
        _ = ValidateOwnershipMarker();
    }

    private string ValidateOwnershipMarker()
    {
        ValidateControlFile(MarkerPath);
        string contents = File.ReadAllText(MarkerPath, Encoding.UTF8);
        Match marker = OwnershipMarker().Match(contents);
        if (!marker.Success)
        {
            throw new InvalidOperationException(
                "The Shrink2Post cache ownership marker is invalid. "
                + "No files were deleted.");
        }

        return marker.Groups["id"].Value;
    }

    private void EnsureLockFile()
    {
        if (File.Exists(LockPath))
        {
            ValidateControlFile(LockPath);
            return;
        }

        if (Directory.Exists(LockPath))
        {
            throw new InvalidOperationException(
                "The Shrink2Post cache lock is not a file.");
        }

        try
        {
            using var _ = new FileStream(
                LockPath,
                FileMode.CreateNew,
                FileAccess.ReadWrite,
                FileShare.ReadWrite);
        }
        catch (IOException) when (File.Exists(LockPath))
        {
            // Another Shrink2Post process created it first.
        }

        SetHidden(LockPath);
        ValidateControlFile(LockPath);
    }

    private static void ValidateControlFile(string path)
    {
        if (!File.Exists(path) || HasReparsePoint(path))
        {
            throw new InvalidOperationException(
                "A Shrink2Post cache control file is missing or unsafe.");
        }
    }

    private static void SetHidden(string path)
    {
        FileAttributes attributes = File.GetAttributes(path);
        if ((attributes & FileAttributes.Hidden) == 0)
        {
            File.SetAttributes(path, attributes | FileAttributes.Hidden);
        }
    }

    private bool IsGeneratedFilePath(string path, string cacheId)
    {
        string fullPath = Path.GetFullPath(path);
        string? parent = Path.GetDirectoryName(fullPath);
        return parent is not null
            && parent.Equals(_rootPath, StringComparison.OrdinalIgnoreCase)
            && GeneratedFileName().Match(Path.GetFileName(fullPath))
                is { Success: true } match
            && match.Groups["cache"].Value.Equals(
                cacheId,
                StringComparison.Ordinal);
    }

    private static bool HasReparsePoint(string path) =>
        (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static string SanitizeBaseName(string baseName)
    {
        var invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        string safeName = new(
            baseName
                .Select(character =>
                    invalidCharacters.Contains(character) ? '_' : character)
                .ToArray());
        safeName = safeName.Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "video";
        }

        return safeName.Length <= 64 ? safeName : safeName[..64];
    }

    private static string NormalizeDirectory(string path) =>
        Path.GetFullPath(path).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);

    private string MarkerPath => Path.Combine(_rootPath, MarkerFileName);
    private string LockPath => Path.Combine(_rootPath, LockFileName);

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeSuffix();

    [GeneratedRegex(
        "^.{1,64}\\.[a-z0-9]+(?:-[a-z0-9]+)*\\.s2p-"
            + "(?<cache>[0-9a-f]{32})-[0-9a-f]{8}\\.mp4$",
        RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedFileName();

    [GeneratedRegex(
        "^Shrink2Post output cache\\r\\n"
            + "owner=komm64\\r\\n"
            + "schema=1\\r\\n"
            + "id=(?<id>[0-9a-f]{32})\\r\\n$",
        RegexOptions.CultureInvariant)]
    private static partial Regex OwnershipMarker();
}

internal sealed record CacheClearResult(int FileCount, long TotalBytes);
