using System.Text.Json;
using SimulatorLab.Core;

try
{
    var command = CommandLine.Parse(args);
    if (command.InspectPath is not null)
    {
        var bundlePath = ResolveBundlePath(command.InspectPath);
        var bundle = CommunityDiagnosticBundleExportService.Inspect(bundlePath);
        Console.WriteLine(bundle.ToHumanReadable());
        return 0;
    }

    if (command.SourceKind is null || command.InputDirectory is null)
        throw new ArgumentException("Export requires --source native|mod-worker and --input <run-directory>.");

    var repositoryRoot = FindRepositoryRoot();
    var buildRoot = Path.Combine(repositoryRoot, ".build");
    var output = command.OutputDirectory is null
        ? Path.Combine(buildRoot, "community-diagnostic")
        : Path.GetFullPath(command.OutputDirectory, repositoryRoot);
    var result = CommunityDiagnosticBundleExportService.Export(new(
        command.SourceKind.Value,
        command.InputDirectory,
        output,
        buildRoot));
    Console.WriteLine($"Bundle: {result.BundlePath}");
    Console.WriteLine($"Summary: {result.SummaryPath}");
    Console.WriteLine(result.Summary);
    return 0;
}
catch (Exception error) when (error is ArgumentException or IOException or InvalidDataException or JsonException)
{
    Console.Error.WriteLine($"ERROR {error.Message}");
    return 1;
}

static string ResolveBundlePath(string path)
{
    var full = Path.GetFullPath(path);
    if (Directory.Exists(full)) full = Path.Combine(full, CommunityDiagnosticBundleExportService.BundleFileName);
    return full;
}

static string FindRepositoryRoot()
{
    var current = new DirectoryInfo(Environment.CurrentDirectory);
    while (current is not null)
    {
        var gitPath = Path.Combine(current.FullName, ".git");
        if (Directory.Exists(gitPath) || File.Exists(gitPath)) return current.FullName;
        current = current.Parent;
    }
    throw new DirectoryNotFoundException("Run the community preview command from inside the repository.");
}

static class CommandLine
{
    public static Parsed Parse(string[] args)
    {
        CommunityDiagnosticSourceKindV1? source = null;
        string? input = null;
        string? output = null;
        string? inspect = null;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--source":
                    source = ParseSource(Next(args, ref index, "--source"));
                    break;
                case "--input":
                    input = Next(args, ref index, "--input");
                    break;
                case "--output":
                    output = Next(args, ref index, "--output");
                    break;
                case "--inspect":
                    inspect = Next(args, ref index, "--inspect");
                    break;
                case "--help":
                case "-h":
                    PrintHelp();
                    Environment.Exit(0);
                    break;
                default:
                    throw new ArgumentException($"Unknown option: {args[index]}");
            }
        }
        if (inspect is not null && (source is not null || input is not null || output is not null))
            throw new ArgumentException("--inspect cannot be combined with export options.");
        return new Parsed(source, input, output, inspect);
    }

    private static CommunityDiagnosticSourceKindV1 ParseSource(string value) => value.Trim().ToLowerInvariant() switch
    {
        "native" or "native-run" => CommunityDiagnosticSourceKindV1.NativeRun,
        "mod-worker" or "worker" => CommunityDiagnosticSourceKindV1.ModWorker,
        _ => throw new ArgumentException("--source must be native or mod-worker."),
    };

    private static string Next(string[] args, ref int index, string option)
    {
        if (++index >= args.Length || string.IsNullOrWhiteSpace(args[index]))
            throw new ArgumentException($"{option} requires a value.");
        return args[index];
    }

    private static void PrintHelp() => Console.WriteLine("dotnet run --project tools/community-preview -- --source native|mod-worker --input <run-directory> [--output <.build-directory>]\ndotnet run --project tools/community-preview -- --inspect <bundle.json|bundle-directory>");
}

internal sealed record Parsed(
    CommunityDiagnosticSourceKindV1? SourceKind,
    string? InputDirectory,
    string? OutputDirectory,
    string? InspectPath);
