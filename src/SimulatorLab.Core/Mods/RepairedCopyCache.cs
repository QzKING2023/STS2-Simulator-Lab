using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// Describes one deterministic, profile-bound write of a repaired assembly.
/// The source path is intentionally omitted from the persisted report so that
/// a report can be reproduced in another checkout without leaking local paths.
/// </summary>
public sealed record RepairedCopyRequestV1
{
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string ModId { get; init; } = "";
    public string SourcePath { get; init; } = "";
    public string SourceLabel { get; init; } = "";
    public string RuleId { get; init; } = "";
}
public sealed record RepairedCopyCacheErrorV1(string Code, string Message);

public sealed record RepairedCopyArtifactV1
{
    public const string SchemaName = "repaired-copy-cache/v1";

    public string Schema { get; init; } = SchemaName;
    public string ProfileId { get; init; } = "";
    public string ProfileDigest { get; init; } = "";
    public string ModId { get; init; } = "";
    public string SourceLabel { get; init; } = "";
    public string RuleId { get; init; } = "";
    public string SourceAssemblySha256 { get; init; } = "";
    public string RepairedAssemblySha256 { get; init; } = "";
    public string RepairedRelativePath { get; init; } = "";
    /// <summary>
    /// Stable cache key used to derive the repaired-copy directory. Keeping it
    /// in the report makes a cache hit auditable without exposing the source
    /// machine path.
    /// </summary>
    public string CacheKey { get; init; } = "";
    /// <summary>
    /// Relative recovery pointer for the runner. It deliberately points into
    /// the dedicated cache root and never back to the source input.
    /// </summary>
    public string RecoveryPointer { get; init; } = "";
    /// <summary>Declares that this artifact was produced from a read-only source.</summary>
    public string SourceProvenance { get; init; } = "read-only-source/v1";
    public bool OriginalBytesPreserved { get; init; }
    public string ReportDigest { get; init; } = "";

    public RepairedCopyArtifactV1 WithComputedDigest() => this with { ReportDigest = ComputeDigest() };

    public string ComputeDigest() => StateDigest.Compute(this with { ReportDigest = "" });

    public string ToJson(bool indented = true) =>
        JsonSerializer.Serialize(this, new JsonSerializerOptions(ProtocolJson.Options) { WriteIndented = indented });

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != SchemaName) errors.Add("Unsupported repaired-copy cache schema.");
        if (string.IsNullOrWhiteSpace(ProfileId)) errors.Add("Repaired-copy profile ID is missing.");
        if (!IsSha256(ProfileDigest)) errors.Add("Repaired-copy profile digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(ModId)) errors.Add("Repaired-copy Mod ID is missing.");
        if (string.IsNullOrWhiteSpace(SourceLabel)) errors.Add("Repaired-copy source label is missing.");
        if (string.IsNullOrWhiteSpace(RuleId)) errors.Add("Repaired-copy rule ID is missing.");
        if (!IsSha256(SourceAssemblySha256)) errors.Add("Source assembly digest is missing or malformed.");
        if (!IsSha256(RepairedAssemblySha256)) errors.Add("Repaired assembly digest is missing or malformed.");
        if (string.IsNullOrWhiteSpace(RepairedRelativePath) || Path.IsPathRooted(RepairedRelativePath))
            errors.Add("Repaired-copy path must be a non-rooted relative path.");
        if (!IsSha256(CacheKey)) errors.Add("Repaired-copy cache key is missing or malformed.");
        if (string.IsNullOrWhiteSpace(RecoveryPointer) || Path.IsPathRooted(RecoveryPointer))
            errors.Add("Repaired-copy recovery pointer must be a non-rooted relative path.");
        else if (!string.Equals(RecoveryPointer, RepairedRelativePath, StringComparison.Ordinal))
            errors.Add("Repaired-copy recovery pointer does not match the repaired path.");
        if (!string.Equals(SourceProvenance, "read-only-source/v1", StringComparison.Ordinal))
            errors.Add("Repaired-copy source provenance is unsupported.");
        if (!OriginalBytesPreserved) errors.Add("Original assembly bytes must be preserved.");
        if (!IsSha256(ReportDigest)) errors.Add("Repaired-copy report digest is missing or malformed.");
        else if (!string.Equals(ReportDigest, ComputeDigest(), StringComparison.OrdinalIgnoreCase))
            errors.Add("Repaired-copy report digest does not match the report content.");
        return errors;
    }

    internal static bool IsSha256(string value) => value.Length == 64 && value.All(Uri.IsHexDigit);
}

public sealed record RepairedCopyCacheResultV1(
    RepairedCopyArtifactV1? Artifact,
    IReadOnlyList<RepairedCopyCacheErrorV1> Errors)
{
    public bool IsSuccess => Artifact is not null && Errors.Count == 0;
}

/// <summary>
/// Writes repaired copies below a dedicated cache root and never writes to the
/// source path. The repair delegate receives a byte copy and must return the
/// repaired bytes. This is a clean-room seam, so it has no dependency on CVC
/// assemblies, rules, or payloads.
/// </summary>
public sealed class RepairedCopyCacheV1
{
    public const string CacheDirectoryName = "repaired-copies";
    private readonly string rootPath;

    public RepairedCopyCacheV1(string rootPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootPath);
        this.rootPath = Path.GetFullPath(rootPath);
        Directory.CreateDirectory(this.rootPath);
    }

    public RepairedCopyCacheResultV1 Materialize(
        CanonicalInputProfileV1 profile,
        RepairedCopyRequestV1 request,
        Func<ReadOnlyMemory<byte>, byte[]> repair)
    {
        ArgumentNullException.ThrowIfNull(profile);
        var profileErrors = profile.Validate();
        if (profileErrors.Count > 0)
            return Failure(new RepairedCopyCacheErrorV1("CACHE-026", "Canonical input profile is invalid."));
        if (AssemblyProfileTargetV1.Validate(profile).Count > 0)
            return Failure(new RepairedCopyCacheErrorV1("CACHE-028", "Canonical input profile is outside the active compatibility target."));
        if (!string.Equals(request.ProfileId, profile.ProfileId, StringComparison.Ordinal) ||
            !string.Equals(request.ProfileDigest, profile.ProfileDigest, StringComparison.OrdinalIgnoreCase))
            return Failure(new RepairedCopyCacheErrorV1("CACHE-027", "Repair request does not match the canonical input profile."));
        return Materialize(request, repair);
    }

    private RepairedCopyCacheResultV1 Materialize(
        RepairedCopyRequestV1 request,
        Func<ReadOnlyMemory<byte>, byte[]> repair)
    {
        ArgumentNullException.ThrowIfNull(repair);
        var requestErrors = ValidateRequest(request);
        if (requestErrors.Count > 0) return new(null, requestErrors);

        string sourcePath;
        try { sourcePath = Path.GetFullPath(request.SourcePath); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        { return Failure(new RepairedCopyCacheErrorV1("CACHE-001", "Source path is invalid.")); }

        if (!File.Exists(sourcePath)) return Failure(new RepairedCopyCacheErrorV1("CACHE-002", "Source assembly file does not exist."));

        byte[] sourceBytes;
        try { sourceBytes = File.ReadAllBytes(sourcePath); }
        catch (IOException) { return Failure(new RepairedCopyCacheErrorV1("CACHE-003", "Source assembly could not be read.")); }
        catch (UnauthorizedAccessException) { return Failure(new RepairedCopyCacheErrorV1("CACHE-004", "Source assembly could not be read.")); }

        var sourceDigest = Sha256(sourceBytes);
        var key = StateDigest.Compute(new { request.ProfileId, request.ProfileDigest, request.ModId, request.RuleId, sourceDigest });
        var relativePath = Path.Combine(request.ProfileId, request.ModId, key, "repaired.bin");
        var reportRelativePath = Path.Combine(request.ProfileId, request.ModId, key, "report.json");
        var repairedPath = ResolveUnderRoot(relativePath);
        var reportPath = ResolveUnderRoot(reportRelativePath);
        if (repairedPath is null || reportPath is null)
            return Failure(new RepairedCopyCacheErrorV1("CACHE-005", "Cache path escapes the configured cache root."));

        if (File.Exists(repairedPath) || File.Exists(reportPath))
            return ReadExisting(request, sourceDigest, relativePath, repairedPath, reportPath);

        byte[] repairedBytes;
        try
        {
            repairedBytes = repair(sourceBytes.ToArray());
        }
        catch (Exception)
        { return Failure(new RepairedCopyCacheErrorV1("CACHE-006", "Repair operation rejected the source bytes.")); }

        if (repairedBytes is null || repairedBytes.Length == 0)
            return Failure(new RepairedCopyCacheErrorV1("CACHE-007", "Repair operation returned no bytes."));

        byte[] sourceAfter;
        try { sourceAfter = File.ReadAllBytes(sourcePath); }
        catch (IOException) { return Failure(new RepairedCopyCacheErrorV1("CACHE-003", "Source assembly could not be read after repair.")); }
        if (!sourceDigest.Equals(Sha256(sourceAfter), StringComparison.OrdinalIgnoreCase))
            return Failure(new RepairedCopyCacheErrorV1("CACHE-008", "Source assembly changed during repair."));

        Directory.CreateDirectory(Path.GetDirectoryName(repairedPath)!);
        var artifact = new RepairedCopyArtifactV1
        {
            ProfileId = request.ProfileId,
            ProfileDigest = request.ProfileDigest,
            ModId = request.ModId,
            SourceLabel = request.SourceLabel,
            RuleId = request.RuleId,
            SourceAssemblySha256 = sourceDigest,
            RepairedAssemblySha256 = Sha256(repairedBytes),
            RepairedRelativePath = relativePath.Replace(Path.DirectorySeparatorChar, '/'),
            CacheKey = key,
            RecoveryPointer = relativePath.Replace(Path.DirectorySeparatorChar, '/'),
            OriginalBytesPreserved = true,
        }.WithComputedDigest();

        var tempRepairedPath = repairedPath + ".tmp-" + Guid.NewGuid().ToString("N");
        var tempReportPath = reportPath + ".tmp-" + Guid.NewGuid().ToString("N");
        var repairedMoved = false;
        try
        {
            WriteDurableBytes(tempRepairedPath, repairedBytes);
            WriteDurableText(tempReportPath, artifact.ToJson());
            File.Move(tempRepairedPath, repairedPath);
            repairedMoved = true;
            File.Move(tempReportPath, reportPath);
        }
        catch (IOException)
        {
            if (repairedMoved) TryDelete(repairedPath);
            return Failure(new RepairedCopyCacheErrorV1("CACHE-009", "Repaired copy could not be written atomically."));
        }
        catch (UnauthorizedAccessException)
        {
            if (repairedMoved) TryDelete(repairedPath);
            return Failure(new RepairedCopyCacheErrorV1("CACHE-010", "Repaired copy could not be written atomically."));
        }
        finally
        {
            TryDelete(tempRepairedPath);
            TryDelete(tempReportPath);
        }

        return new(artifact, Array.Empty<RepairedCopyCacheErrorV1>());
    }

    private RepairedCopyCacheResultV1 ReadExisting(
        RepairedCopyRequestV1 request,
        string sourceDigest,
        string relativePath,
        string repairedPath,
        string reportPath)
    {
        if (!File.Exists(repairedPath) || !File.Exists(reportPath))
            return Failure(new RepairedCopyCacheErrorV1("CACHE-011", "Cache entry is incomplete."));
        try
        {
            var artifact = JsonSerializer.Deserialize<RepairedCopyArtifactV1>(File.ReadAllText(reportPath), ProtocolJson.Options);
            if (artifact is null || artifact.Validate().Count > 0)
                return Failure(new RepairedCopyCacheErrorV1("CACHE-012", "Cache report is invalid."));
            if (!string.Equals(artifact.ProfileId, request.ProfileId, StringComparison.Ordinal) ||
                !string.Equals(artifact.ProfileDigest, request.ProfileDigest, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(artifact.ModId, request.ModId, StringComparison.Ordinal) ||
                !string.Equals(artifact.SourceLabel, request.SourceLabel, StringComparison.Ordinal) ||
                !string.Equals(artifact.RuleId, request.RuleId, StringComparison.Ordinal) ||
                !string.Equals(artifact.SourceAssemblySha256, sourceDigest, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(artifact.RepairedRelativePath, relativePath.Replace(Path.DirectorySeparatorChar, '/'), StringComparison.Ordinal) ||
                !string.Equals(artifact.CacheKey, Path.GetFileName(Path.GetDirectoryName(repairedPath)!), StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(artifact.RecoveryPointer, artifact.RepairedRelativePath, StringComparison.Ordinal))
                return Failure(new RepairedCopyCacheErrorV1("CACHE-013", "Cache entry does not match the request."));
            if (!string.Equals(artifact.RepairedAssemblySha256, Sha256(File.ReadAllBytes(repairedPath)), StringComparison.OrdinalIgnoreCase))
                return Failure(new RepairedCopyCacheErrorV1("CACHE-014", "Cached repaired bytes do not match the report."));
            return new(artifact, Array.Empty<RepairedCopyCacheErrorV1>());
        }
        catch (JsonException) { return Failure(new RepairedCopyCacheErrorV1("CACHE-012", "Cache report is invalid.")); }
        catch (IOException) { return Failure(new RepairedCopyCacheErrorV1("CACHE-015", "Cache entry could not be read.")); }
    }

    private string? ResolveUnderRoot(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(rootPath, relativePath));
        return fullPath.StartsWith(rootPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? fullPath
            : null;
    }

    private static List<RepairedCopyCacheErrorV1> ValidateRequest(RepairedCopyRequestV1 request)
    {
        var errors = new List<RepairedCopyCacheErrorV1>();
        if (string.IsNullOrWhiteSpace(request.ProfileId)) errors.Add(new("CACHE-020", "Profile ID is missing."));
        if (!RepairedCopyArtifactV1.IsSha256(request.ProfileDigest)) errors.Add(new("CACHE-021", "Profile digest is missing or malformed."));
        if (string.IsNullOrWhiteSpace(request.ModId)) errors.Add(new("CACHE-022", "Mod ID is missing."));
        if (string.IsNullOrWhiteSpace(request.SourcePath)) errors.Add(new("CACHE-023", "Source path is missing."));
        if (string.IsNullOrWhiteSpace(request.SourceLabel)) errors.Add(new("CACHE-024", "Source label is missing."));
        if (string.IsNullOrWhiteSpace(request.RuleId)) errors.Add(new("CACHE-025", "Rule ID is missing."));
        return errors;
    }

    private static RepairedCopyCacheResultV1 Failure(params RepairedCopyCacheErrorV1[] errors) => new(null, errors);
    private static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    private static void WriteDurableBytes(string path, byte[] bytes)
    {
        using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None,
            1024 * 1024, FileOptions.WriteThrough);
        stream.Write(bytes, 0, bytes.Length);
        stream.Flush(flushToDisk: true);
    }

    private static void WriteDurableText(string path, string text)
    {
        var bytes = new UTF8Encoding(false).GetBytes(text);
        WriteDurableBytes(path, bytes);
    }
    private static string Sha256(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
