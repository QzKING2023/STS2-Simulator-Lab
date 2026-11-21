using System.Text;

namespace SimulatorLab.Core;

public enum CommunityDiagnosticSourceKindV1
{
    NativeRun,
    ModWorker,
}

public sealed record CommunityDiagnosticExportRequestV1(
    CommunityDiagnosticSourceKindV1 SourceKind,
    string InputDirectory,
    string OutputDirectory,
    string PermittedOutputRoot);

public sealed record CommunityDiagnosticExportResultV1(
    CommunityDiagnosticBundleV1 Bundle,
    string BundlePath,
    string SummaryPath)
{
    public string Summary => Bundle.ToHumanReadable();
}

/// <summary>
/// The local, offline export seam shared by the native-run and Mod-worker
/// entry points. Source adapters select evidence; this service only writes
/// the projected bundle and review summary under the caller's build root.
/// </summary>
public static class CommunityDiagnosticBundleExportService
{
    public const string BundleFileName = "community-diagnostic-bundle.json";
    public const string SummaryFileName = "community-diagnostic-summary.txt";

    public static CommunityDiagnosticExportResultV1 Export(CommunityDiagnosticExportRequestV1 request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var input = RequireDirectory(request.InputDirectory, "Input directory");
        var outputRoot = RequireDirectoryOrCreate(request.PermittedOutputRoot, "Permitted output root");
        var output = ResolveUnderRoot(outputRoot, request.OutputDirectory, "Output directory");

        var bundle = request.SourceKind switch
        {
            CommunityDiagnosticSourceKindV1.NativeRun => NativeRunDiagnosticBundleAdapter.ExportDirectory(input),
            CommunityDiagnosticSourceKindV1.ModWorker => ModWorkerDiagnosticBundleAdapter.ExportDirectory(input),
            _ => throw new ArgumentOutOfRangeException(nameof(request.SourceKind)),
        };
        var errors = bundle.Validate();
        if (errors.Count > 0)
            throw new InvalidDataException($"Projected diagnostic bundle is invalid: {string.Join("; ", errors)}");

        Directory.CreateDirectory(output);
        EnsureWritableFile(output, BundleFileName);
        EnsureWritableFile(output, SummaryFileName);
        var bundlePath = Path.Combine(output, BundleFileName);
        var summaryPath = Path.Combine(output, SummaryFileName);
        WriteUtf8(bundlePath, bundle.ToJson());
        WriteUtf8(summaryPath, bundle.ToHumanReadable() + Environment.NewLine);
        return new CommunityDiagnosticExportResultV1(bundle, bundlePath, summaryPath);
    }

    public static CommunityDiagnosticBundleV1 Inspect(string bundlePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bundlePath);
        var path = Path.GetFullPath(bundlePath);
        var item = new FileInfo(path);
        if (!item.Exists) throw new FileNotFoundException("Diagnostic bundle is missing.", path);
        if (IsReparsePoint(item)) throw new IOException("Diagnostic bundle cannot be a reparse point.");
        var bundle = CommunityDiagnosticBundleV1.FromJson(File.ReadAllText(path, Encoding.UTF8));
        var errors = bundle.Validate();
        if (errors.Count > 0)
            throw new InvalidDataException($"Diagnostic bundle is invalid: {string.Join("; ", errors)}");
        return bundle;
    }

    private static string RequireDirectory(string path, string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        var item = new DirectoryInfo(full);
        if (!item.Exists) throw new DirectoryNotFoundException($"{label} is missing: {full}");
        if (IsReparsePoint(item)) throw new IOException($"{label} cannot be a reparse point: {full}");
        return full;
    }

    private static string RequireDirectoryOrCreate(string path, string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var full = Path.GetFullPath(path);
        if (Directory.Exists(full)) return RequireDirectory(full, label);
        var parent = Directory.GetParent(full)?.FullName
            ?? throw new IOException($"{label} has no parent: {full}");
        RequireDirectory(parent, $"{label} parent");
        Directory.CreateDirectory(full);
        return RequireDirectory(full, label);
    }

    private static string ResolveUnderRoot(string root, string requested, string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(requested);
        var candidate = Path.GetFullPath(requested, root);
        var prefix = root.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            throw new IOException($"{label} must stay under the permitted output root: {candidate}");
        EnsureNoReparsePath(root, candidate, label);
        return candidate;
    }

    private static void EnsureNoReparsePath(string root, string candidate, string label)
    {
        var relative = Path.GetRelativePath(root, candidate);
        var current = root;
        if (IsReparsePoint(new DirectoryInfo(current)))
            throw new IOException($"Permitted output root cannot be a reparse point: {current}");
        foreach (var segment in relative.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar,
                     StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            current = Path.Combine(current, segment);
            if (Directory.Exists(current) && IsReparsePoint(new DirectoryInfo(current)))
                throw new IOException($"{label} cannot cross a reparse point: {current}");
        }
    }

    private static void EnsureWritableFile(string output, string name)
    {
        var path = Path.Combine(output, name);
        if (File.Exists(path) && IsReparsePoint(new FileInfo(path)))
            throw new IOException($"Output file cannot be a reparse point: {path}");
    }

    private static void WriteUtf8(string path, string contents) =>
        File.WriteAllText(path, contents, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));

    private static bool IsReparsePoint(FileSystemInfo item) =>
        (item.Attributes & FileAttributes.ReparsePoint) != 0;
}
