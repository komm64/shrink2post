using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Shrink2Post.Core;

public sealed partial class OutputCache
{
    public const string MarkerFileName = ".shrink2post-cache";
    private const string LockFileName = ".shrink2post-cache.lock";
    private const string MarkerPrefix =
        "Shrink2Post output cache\r\n"
        + "owner=komm64\r\n"
        + "schema=1\r\n"
        + "id=";
    private readonly string _rootPath;
    private readonly string _safetyAnchorPath;
    private readonly object _initializationLock = new();

    public OutputCache(string rootPath, string safetyAnchorPath)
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
            string name = $"{baseName}.{suffix}.s2p-{fileId}";
            string candidate = Path.Combine(
                _rootPath,
                $"{name}-{CreateTag(name, cacheId)}.mp4");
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

    public static OutputCache CreateDefault()
    {
        string localAppData = AppDirectories.GetLocalDataRoot();

        return new OutputCache(
            Path.Combine(localAppData, "komm64", "Shrink2Post", "Cache"),
            localAppData);
    }

    private void ValidateLocation()
    {
        string anchorPrefix = _safetyAnchorPath
            + Path.DirectorySeparatorChar;
        if (_rootPath.Equals(_safetyAnchorPath, PathComparison)
            || !_rootPath.StartsWith(
                anchorPrefix,
                PathComparison)
            || Path.GetPathRoot(_rootPath)?.Equals(
                _rootPath,
                PathComparison) == true)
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
                    PathComparison))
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
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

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
        string fileName = Path.GetFileName(fullPath);
        Match match = GeneratedFileName().Match(fileName);
        if (parent is null
            || !parent.Equals(_rootPath, PathComparison)
            || !match.Success)
        {
            return false;
        }

        Group tag = match.Groups["tag"];
        return tag.Success
            ? tag.Value.Equals(
                CreateTag(fileName[..(tag.Index - 1)], cacheId),
                StringComparison.Ordinal)
            : match.Groups["cache"].Value.Equals(
                cacheId,
                StringComparison.Ordinal);
    }

    // Proves that this cache made the file without showing the cache ID, which
    // would link all videos pasted from one installation.
    private static string CreateTag(string name, string cacheId) =>
        Convert.ToHexStringLower(
            HMACSHA256.HashData(
                Encoding.UTF8.GetBytes(cacheId),
                Encoding.UTF8.GetBytes(name)))[..16];

    private static bool HasReparsePoint(string path) =>
        (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

    private static string SanitizeBaseName(string baseName)
    {
        // The input can be an earlier output with the cache ID in its name.
        baseName = EarlierOutputPart().Replace(baseName, string.Empty);
        var invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        string safeName = new(
            baseName
                .Select((character, index) =>
                    invalidCharacters.Contains(character)
                    || IsUnpairedSurrogate(baseName, index)
                        ? '_'
                        : character)
                .ToArray());
        safeName = safeName.Trim(' ', '.');
        if (string.IsNullOrWhiteSpace(safeName))
        {
            safeName = "video";
        }

        if (safeName.Length <= 64)
        {
            return safeName;
        }

        // Do not keep half of a surrogate pair, such as an emoji.
        return safeName[..(char.IsHighSurrogate(safeName[63]) ? 63 : 64)];
    }

    private static bool IsUnpairedSurrogate(string text, int index) =>
        char.IsSurrogate(text[index])
        && !char.IsSurrogatePair(text, index)
        && (index == 0 || !char.IsSurrogatePair(text, index - 1));

    private static string NormalizeDirectory(string path) =>
        Path.GetFullPath(path).TrimEnd(
            Path.DirectorySeparatorChar,
            Path.AltDirectorySeparatorChar);

    private string MarkerPath => Path.Combine(_rootPath, MarkerFileName);
    private string LockPath => Path.Combine(_rootPath, LockFileName);
    private static StringComparison PathComparison =>
        OperatingSystem.IsWindows()
            ? StringComparison.OrdinalIgnoreCase
            : StringComparison.Ordinal;

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeSuffix();

    // Version 0.2.5 and earlier used the cache ID instead of a tag.
    [GeneratedRegex(
        "^.{1,64}\\.[a-z0-9]+(?:-[a-z0-9]+)*\\.s2p-"
            + "(?:[0-9a-f]{8}-(?<tag>[0-9a-f]{16})"
            + "|(?<cache>[0-9a-f]{32})-[0-9a-f]{8})\\.mp4$",
        RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedFileName();

    // Also matches an ID that was cut or has " (1)" behind it.
    [GeneratedRegex(
        "\\.[a-z0-9]+(?:-[a-z0-9]+)*\\.s2p-[0-9a-f].*$",
        RegexOptions.CultureInvariant | RegexOptions.Singleline)]
    private static partial Regex EarlierOutputPart();

    [GeneratedRegex(
        "^Shrink2Post output cache\\r\\n"
            + "owner=komm64\\r\\n"
            + "schema=1\\r\\n"
            + "id=(?<id>[0-9a-f]{32})\\r\\n$",
        RegexOptions.CultureInvariant)]
    private static partial Regex OwnershipMarker();
}

public sealed record CacheClearResult(int FileCount, long TotalBytes);
