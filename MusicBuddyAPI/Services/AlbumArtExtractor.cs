using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Memory;
using System.IO.Enumeration;
using SkiaSharp;

namespace MusicBuddyAPI.Services;

public class AlbumArtExtractor
{
    public const int DefaultThumbnailSize = 300;
    private const int MinThumbnailSize = 64;
    private const int MaxThumbnailSize = 600;
    private const int MaxConcurrentExtractions = 4;

    public static readonly byte[] PlaceholderPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    public const string PlaceholderEtag = "\"ph\"";

    private readonly FileCacheService _fileCache;
    private readonly IMemoryCache _memoryCache;
    private readonly ILogger<AlbumArtExtractor> _logger;
    private readonly ConcurrentDictionary<string, byte> _trackedKeys = new();
    private readonly ConcurrentDictionary<string, Task<ArtEntry>> _inFlight = new();
    private readonly SemaphoreSlim _extractionLimit = new(MaxConcurrentExtractions, MaxConcurrentExtractions);
    private readonly string? _thumbnailDir;

    public AlbumArtExtractor(
        FileCacheService fileCache,
        IMemoryCache memoryCache,
        IConfiguration config,
        ILogger<AlbumArtExtractor> logger)
    {
        _fileCache = fileCache;
        _memoryCache = memoryCache;
        _logger = logger;

        var thumbnailDir = ResolveThumbnailDir(config["AlbumArt:ThumbnailCacheDir"]);
        try
        {
            Directory.CreateDirectory(thumbnailDir);
            _thumbnailDir = thumbnailDir;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Thumbnail disk cache unavailable at {Dir}; thumbnails will only be cached in memory", thumbnailDir);
        }
    }

    public void ClearAll()
    {
        foreach (var key in _trackedKeys.Keys.ToList())
        {
            _memoryCache.Remove(key);
            _trackedKeys.TryRemove(key, out _);
        }

        if (_thumbnailDir is not null)
        {
            foreach (var file in Directory.EnumerateFiles(_thumbnailDir))
            {
                try { File.Delete(file); }
                catch (Exception ex) { _logger.LogDebug(ex, "Could not delete thumbnail {File}", file); }
            }
        }

        _logger.LogInformation("Album art cache cleared ({Count} entries)", _trackedKeys.Count);
    }

    private static string ResolveThumbnailDir(string? configured)
    {
        var dir = string.IsNullOrWhiteSpace(configured)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MusicBuddy", "thumbnails")
            : configured;
        if (dir.StartsWith("~/", StringComparison.Ordinal))
            dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), dir[2..]);
        return Environment.ExpandEnvironmentVariables(dir);
    }

    private string? ThumbnailFile(string fullPath, int size)
    {
        if (_thumbnailDir is null) return null;

        var stamp = File.GetLastWriteTimeUtc(fullPath).Ticks;
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{fullPath}|{stamp}|{size}")));
        return Path.Combine(_thumbnailDir, hash + ".jpg");
    }

    private static bool TryReadThumbnail(string file, out byte[] bytes)
    {
        try
        {
            bytes = File.ReadAllBytes(file);
            return bytes.Length > 0;
        }
        catch
        {
            bytes = Array.Empty<byte>();
            return false;
        }
    }

    private void SaveThumbnail(string file, byte[] bytes)
    {
        try
        {
            var tmp = file + ".tmp";
            File.WriteAllBytes(tmp, bytes);
            File.Move(tmp, file, overwrite: true);
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Could not write thumbnail {File}", file);
        }
    }

    private sealed class ArtEntry
    {
        public byte[] Bytes { get; set; } = Array.Empty<byte>();
        public string MimeType { get; set; } = "image/jpeg";
        public string Etag { get; set; } = "";
        public bool Found => Bytes.Length > 0;
    }

    public Task<(byte[] Bytes, string MimeType, string Etag)?> GetAsync(string path, CancellationToken ct)
        => GetArtAsync(path, size: null, ct);

    public Task<(byte[] Bytes, string MimeType, string Etag)?> GetThumbnailAsync(string path, int size, CancellationToken ct)
        => GetArtAsync(path, Math.Clamp(size, MinThumbnailSize, MaxThumbnailSize), ct);

    private async Task<(byte[] Bytes, string MimeType, string Etag)?> GetArtAsync(string path, int? size, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;

        var cacheKey = size is int s ? $"albumart:{path}:thumb{s}" : $"albumart:{path}";
        if (_memoryCache.TryGetValue(cacheKey, out ArtEntry? cached) && cached is not null)
            return cached.Found ? (cached.Bytes, cached.MimeType, cached.Etag) : null;

        var task = _inFlight.GetOrAdd(cacheKey, _ => LoadEntryAsync(cacheKey, path, size));
        try
        {
            var entry = await task.WaitAsync(ct);
            return entry.Found ? (entry.Bytes, entry.MimeType, entry.Etag) : null;
        }
        finally
        {
            _inFlight.TryRemove(new KeyValuePair<string, Task<ArtEntry>>(cacheKey, task));
        }
    }

    private async Task<ArtEntry> LoadEntryAsync(string cacheKey, string path, int? size)
    {
        await _extractionLimit.WaitAsync();
        try
        {
            var entry = await Task.Run(() => BuildEntry(path, size));
            _trackedKeys.TryAdd(cacheKey, 0);
            _memoryCache.Set(cacheKey, entry);
            return entry;
        }
        finally
        {
            _extractionLimit.Release();
        }
    }

    private ArtEntry BuildEntry(string path, int? size)
    {
        try
        {
            var fullPath = _fileCache.ResolveFilePath(path);
            if (fullPath is null) return new ArtEntry();

            var thumbFile = size is int sizeForFile ? ThumbnailFile(fullPath, sizeForFile) : null;
            if (thumbFile is not null && TryReadThumbnail(thumbFile, out var diskBytes))
                return new ArtEntry { Bytes = diskBytes, MimeType = "image/jpeg", Etag = ComputeEtag(diskBytes) };

            using var tagFile = TagLib.File.Create(fullPath);
            byte[] bytes;
            string mimeType;
            if (tagFile.Tag.Pictures.Length == 0)
            {
                var folderBytes = FindFolderArt(fullPath);
                if (folderBytes is null) return new ArtEntry();

                bytes = folderBytes;
                mimeType = "image/jpeg";
                _logger.LogDebug("Album art (folder fallback) for {Path} ({Size} bytes)", path, folderBytes.Length);
            }
            else
            {
                var picture = tagFile.Tag.Pictures[0];
                bytes = picture.Data.Data;
                mimeType = picture.MimeType ?? "image/jpeg";
                _logger.LogDebug("Album art extracted for {Path} ({Size} bytes)", path, bytes.Length);
            }

            if (size is int thumbSize)
            {
                try
                {
                    bytes = MakeThumbnail(bytes, thumbSize);
                    mimeType = "image/jpeg";
                    if (thumbFile is not null) SaveThumbnail(thumbFile, bytes);
                }
                catch (Exception ex)
                {
                    _logger.LogDebug(ex, "Thumbnail generation failed for {Path}, serving original", path);
                }
            }

            return new ArtEntry { Bytes = bytes, MimeType = mimeType, Etag = ComputeEtag(bytes) };
        }
        catch
        {
            return new ArtEntry();
        }
    }

    private static byte[] MakeThumbnail(byte[] source, int size)
    {
        using var original = SKBitmap.Decode(source)
            ?? throw new InvalidDataException("Image could not be decoded");

        var scale = Math.Min(1f, Math.Min((float)size / original.Width, (float)size / original.Height));
        var width = Math.Max(1, (int)Math.Round(original.Width * scale));
        var height = Math.Max(1, (int)Math.Round(original.Height * scale));

        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Opaque);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.White);
        using var image = SKImage.FromBitmap(original);
        canvas.DrawImage(image, new SKRect(0, 0, width, height), new SKSamplingOptions(SKCubicResampler.Mitchell));

        using var snapshot = surface.Snapshot();
        using var data = snapshot.Encode(SKEncodedImageFormat.Jpeg, 80);
        return data.ToArray();
    }

    private static string ComputeEtag(byte[] bytes)
    {
        return "\"" + Convert.ToBase64String(System.Security.Cryptography.SHA256.HashData(bytes)) + "\"";
    }

    private static byte[]? FindFolderArt(string filePath)
    {
        var dir = Path.GetDirectoryName(filePath);
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir))
        {
            return null;
        }

        string[] patterns =
        {
            "AlbumArt_*_Large.jpg",
            "Cover.jpg",
            "Folder.jpg"
        };

        var files = Directory.EnumerateFiles(dir).ToList();

        bool HasMatch(string file, string pattern)
        {
            return FileSystemName.MatchesSimpleExpression(
                pattern,
                Path.GetFileName(file),
                ignoreCase: true
            );
        }

        string? firstMatch =
            patterns
                .SelectMany(pattern =>
                    files.Where(f => HasMatch(f, pattern)))
                .FirstOrDefault();

        return firstMatch is null ? null : System.IO.File.ReadAllBytes(firstMatch);
    }
}
