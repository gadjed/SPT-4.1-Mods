using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using SPTarkov.DI.Annotations;
using Path = System.IO.Path;

namespace ModInventory;

[Injectable(InjectionType.Singleton)]
public class InventoryService
{
    public const string TokenHeader = "X-ModInventory-Token";

    private readonly SemaphoreSlim _buildLock = new(1, 1);
    private readonly Dictionary<string, CachedHash> _hashCache = new(StringComparer.OrdinalIgnoreCase);
    private ModConfig _config = new();
    private List<Regex> _excludeRegexes = [];

    public string GameRoot { get; private set; } = "";

    public ModConfig Config => _config;

    public void Initialize(string modFolder, ModConfig config)
    {
        _config = config;
        _config.ScanRoots = _config.ScanRoots
            .Select(r => NormalizeRel(r).TrimEnd('/'))
            .Where(r => r.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        _excludeRegexes = _config.ExcludePatterns.Select(GlobToRegex).ToList();
        _config.ExtraFiles = _config.ExtraFiles
            .Select(NormalizeRel)
            .Where(r => r.Length > 0 && !r.Split('/').Any(seg => seg is ".." or "."))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        GameRoot = ResolveGameRoot(modFolder);
    }

    public bool IsAuthorized(string? token)
    {
        if (!_config.RequireToken)
        {
            return true;
        }

        if (string.IsNullOrEmpty(token) || string.IsNullOrEmpty(_config.AccessToken))
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(token),
            Encoding.UTF8.GetBytes(_config.AccessToken)
        );
    }

    /// <summary>
    /// Builds the manifest. File hashes are cached by (size, last write time), so only new or
    /// changed files are re-hashed; the first call after server start indexes everything.
    /// </summary>
    public async Task<(ModsManifestDto Manifest, IndexStats Stats)> BuildManifestAsync(CancellationToken cancellationToken = default)
    {
        EnsureReady();
        await _buildLock.WaitAsync(cancellationToken);
        try
        {
            return BuildManifestLocked(cancellationToken);
        }
        finally
        {
            _buildLock.Release();
        }
    }

    private (ModsManifestDto, IndexStats) BuildManifestLocked(CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        var stats = new IndexStats();
        var mods = new Dictionary<string, ModEntryDto>(StringComparer.OrdinalIgnoreCase);
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rootRel in _config.ScanRoots)
        {
            var absoluteRoot = Path.Combine(GameRoot, rootRel.Replace('/', Path.DirectorySeparatorChar));
            if (!Directory.Exists(absoluteRoot))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(absoluteRoot, "*", SearchOption.AllDirectories))
            {
                cancellationToken.ThrowIfCancellationRequested();

                var rel = NormalizeRel(Path.GetRelativePath(GameRoot, file));
                var underRoot = rel.Length > rootRel.Length ? rel[(rootRel.Length + 1)..] : rel;
                if (IsExcludedPath(rel, underRoot))
                {
                    continue;
                }

                var modId = InferModId(underRoot, rel);
                if (IsExcludedMod(modId))
                {
                    continue;
                }

                var info = new FileInfo(file);
                var sha = GetOrComputeHash(file, info, stats);
                seen.Add(file);

                // The same mod id can live in both plugins/ and patchers/ - keep them apart.
                var modKey = rootRel + "|" + modId;
                if (!mods.TryGetValue(modKey, out var entry))
                {
                    entry = new ModEntryDto { Id = modId, Root = rootRel };
                    mods[modKey] = entry;
                }

                entry.Files.Add(new ManifestFileDto { Path = rel, Sha256 = sha, Size = info.Length });
                stats.Files++;
                stats.Bytes += info.Length;
            }
        }

        // Single extra files (outside scan roots); listed under a pseudo mod with an empty root.
        foreach (var rel in _config.ExtraFiles)
        {
            var file = Path.Combine(GameRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(file))
            {
                continue;
            }

            var info = new FileInfo(file);
            var sha = GetOrComputeHash(file, info, stats);
            seen.Add(file);
            if (!mods.TryGetValue("|extra-files", out var extra))
            {
                extra = new ModEntryDto { Id = "extra-files", Root = "" };
                mods["|extra-files"] = extra;
            }

            extra.Files.Add(new ManifestFileDto { Path = rel, Sha256 = sha, Size = info.Length });
            stats.Files++;
            stats.Bytes += info.Length;
        }

        // Forget hashes of files that disappeared.
        foreach (var stale in _hashCache.Keys.Where(k => !seen.Contains(k)).ToList())
        {
            _hashCache.Remove(stale);
        }

        foreach (var entry in mods.Values)
        {
            entry.Files.Sort((a, b) => string.Compare(a.Path, b.Path, StringComparison.OrdinalIgnoreCase));
            entry.Size = entry.Files.Sum(f => f.Size);
        }

        stats.Elapsed = sw.Elapsed;
        var manifest = new ModsManifestDto
        {
            Spt = "4.1.6",
            Revision = DateTime.UtcNow.ToString("o"),
            UpdaterVersion = UpdaterService.UpdaterVersion,
            ScanRoots = [.. _config.ScanRoots],
            ExcludePatterns = [.. _config.ExcludePatterns],
            FileCount = stats.Files,
            TotalSize = stats.Bytes,
            Mods = mods.Values
                .OrderBy(m => m.Id, StringComparer.OrdinalIgnoreCase)
                .ThenBy(m => m.Root, StringComparer.OrdinalIgnoreCase)
                .ToList(),
        };
        return (manifest, stats);
    }

    public (bool Ok, string? AbsolutePath, string? Error) ResolveAllowedFile(string relativePath)
    {
        EnsureReady();
        var rel = NormalizeRel(relativePath);
        // Reject ".." / "." path segments (file names like "a...b.meta" are fine).
        if (Path.IsPathRooted(relativePath) || rel.Split('/').Any(seg => seg is ".." or "." or ""))
        {
            return (false, null, "Invalid path.");
        }

        var isExtra = _config.ExtraFiles.Any(x => string.Equals(x, rel, StringComparison.OrdinalIgnoreCase));
        if (!isExtra)
        {
            var root = _config.ScanRoots.FirstOrDefault(r =>
                rel.StartsWith(r + "/", StringComparison.OrdinalIgnoreCase));
            if (root is null)
            {
                return (false, null, "Path outside allowlist.");
            }

            var underRoot = rel[(root.Length + 1)..];
            if (IsExcludedPath(rel, underRoot) || IsExcludedMod(InferModId(underRoot, rel)))
            {
                return (false, null, "Path excluded.");
            }
        }

        var absolute = Path.GetFullPath(Path.Combine(GameRoot, rel.Replace('/', Path.DirectorySeparatorChar)));
        var rootFull = Path.GetFullPath(GameRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if (!absolute.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase))
        {
            return (false, null, "Path escaped game root.");
        }

        if (!File.Exists(absolute))
        {
            return (false, null, "File not found.");
        }

        return (true, absolute, null);
    }

    private string GetOrComputeHash(string file, FileInfo info, IndexStats stats)
    {
        var ticks = info.LastWriteTimeUtc.Ticks;
        if (_hashCache.TryGetValue(file, out var cached) && cached.Size == info.Length && cached.WriteTicks == ticks)
        {
            return cached.Sha256;
        }

        var sha = Sha256File(file);
        _hashCache[file] = new CachedHash(info.Length, ticks, sha);
        stats.HashedFiles++;
        stats.HashedBytes += info.Length;
        return sha;
    }

    private void EnsureReady()
    {
        if (string.IsNullOrEmpty(GameRoot))
        {
            throw new InvalidOperationException("ModInventory is not initialized.");
        }
    }

    private bool IsExcludedMod(string modId) =>
        _config.ExcludeModFolders.Any(x => string.Equals(x, modId, StringComparison.OrdinalIgnoreCase));

    private bool IsExcludedPath(string rel, string underRoot) =>
        _excludeRegexes.Any(r => r.IsMatch(underRoot) || r.IsMatch(rel));

    private static string InferModId(string underRoot, string rel)
    {
        var first = underRoot.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        if (string.IsNullOrEmpty(first))
        {
            return Path.GetFileNameWithoutExtension(rel);
        }

        // Loose file directly in plugins/ or patchers/
        return underRoot.Contains('/') ? first : Path.GetFileNameWithoutExtension(first);
    }

    private static Regex GlobToRegex(string glob)
    {
        var g = NormalizeRel(glob);
        var sb = new StringBuilder("^");
        for (var i = 0; i < g.Length; i++)
        {
            var c = g[i];
            if (c == '*')
            {
                if (i + 1 < g.Length && g[i + 1] == '*')
                {
                    i++;
                    if (i + 1 < g.Length && g[i + 1] == '/')
                    {
                        i++;
                        sb.Append("(?:.*/)?"); // "**/" = zero or more folders
                    }
                    else
                    {
                        sb.Append(".*");
                    }
                }
                else
                {
                    sb.Append("[^/]*");
                }
            }
            else if (c == '?')
            {
                sb.Append("[^/]");
            }
            else
            {
                sb.Append(Regex.Escape(c.ToString()));
            }
        }

        sb.Append('$');
        return new Regex(sb.ToString(), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);
    }

    private static string ResolveGameRoot(string modFolder)
    {
        // <game root>/SPT_Runtime/user/mods/ModInventory (SPT 4.1 layout)
        var full = Path.GetFullPath(modFolder);
        var runtime = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(full)));
        if (!string.IsNullOrEmpty(runtime) &&
            string.Equals(Path.GetFileName(runtime), "SPT_Runtime", StringComparison.OrdinalIgnoreCase))
        {
            var parent = Path.GetDirectoryName(runtime);
            if (!string.IsNullOrEmpty(parent) && LooksLikeGameRoot(parent))
            {
                return parent;
            }
        }

        throw new InvalidOperationException(
            $"Could not resolve game root from mod folder '{modFolder}'. Expected <game root>/SPT_Runtime/user/mods/ModInventory."
        );
    }

    private static bool LooksLikeGameRoot(string path) =>
        Directory.Exists(Path.Combine(path, "BepInEx"))
        || File.Exists(Path.Combine(path, "EscapeFromTarkov.exe"));

    private static string NormalizeRel(string path) =>
        path.Replace('\\', '/').TrimStart('/');

    private static string Sha256File(string absolutePath)
    {
        using var stream = new FileStream(absolutePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 1 << 20);
        var hash = SHA256.HashData(stream);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private sealed record CachedHash(long Size, long WriteTicks, string Sha256);
}

public sealed class IndexStats
{
    public int Files { get; set; }
    public long Bytes { get; set; }
    public int HashedFiles { get; set; }
    public long HashedBytes { get; set; }
    public TimeSpan Elapsed { get; set; }
}

public sealed class ModsManifestDto
{
    [JsonPropertyName("spt")]
    public string Spt { get; set; } = "4.1.6";

    [JsonPropertyName("revision")]
    public string Revision { get; set; } = "";

    [JsonPropertyName("updaterVersion")]
    public string UpdaterVersion { get; set; } = "";

    [JsonPropertyName("scanRoots")]
    public List<string> ScanRoots { get; set; } = [];

    [JsonPropertyName("excludePatterns")]
    public List<string> ExcludePatterns { get; set; } = [];

    [JsonPropertyName("fileCount")]
    public int FileCount { get; set; }

    [JsonPropertyName("totalSize")]
    public long TotalSize { get; set; }

    [JsonPropertyName("mods")]
    public List<ModEntryDto> Mods { get; set; } = [];
}

public sealed class ModEntryDto
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("root")]
    public string Root { get; set; } = "";

    [JsonPropertyName("size")]
    public long Size { get; set; }

    [JsonPropertyName("files")]
    public List<ManifestFileDto> Files { get; set; } = [];
}

public sealed class ManifestFileDto
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = "";

    [JsonPropertyName("sha256")]
    public string Sha256 { get; set; } = "";

    [JsonPropertyName("size")]
    public long Size { get; set; }
}
