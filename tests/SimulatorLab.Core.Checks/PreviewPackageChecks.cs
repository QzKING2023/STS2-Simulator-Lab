using System.Text.Json;

namespace SimulatorLab.Core.Checks;

/// <summary>
/// Checks the public preview package seam without requiring game or Mod
/// assemblies. The package manifest and Issue form are release inputs, so the
/// check verifies their required vocabulary and exclusion boundary.
/// </summary>
public static class PreviewPackageChecks
{
    public static void Run(Action<string, bool> check)
    {
        var root = FindRepositoryRoot();
        var preview = Path.Combine(root, "docs", "preview");
        var manifestPath = Path.Combine(preview, "PREVIEW_PACKAGE_MANIFEST.json");
        var guidePath = Path.Combine(preview, "DEVELOPER_COMPATIBILITY_PREVIEW.md");
        var templatePath = Path.Combine(root, ".github", "ISSUE_TEMPLATE", "community-diagnostic-bundle.yml");
        var packageScript = Path.Combine(root, "tools", "community-preview", "package-preview.ps1");
        var exportScript = Path.Combine(root, "tools", "community-preview", "export-community-diagnostic.ps1");
        var runnerProgram = Path.Combine(root, "tools", "community-preview", "Program.cs");

        check("preview package manifest exists", File.Exists(manifestPath));
        check("preview release guide exists", File.Exists(guidePath));
        check("preview Issue form exists", File.Exists(templatePath));
        check("preview package script exists", File.Exists(packageScript));
        check("preview export wrapper exists", File.Exists(exportScript));
        check("preview runner source exists", File.Exists(runnerProgram));
        if (!File.Exists(manifestPath) || !File.Exists(guidePath) || !File.Exists(templatePath)
            || !File.Exists(packageScript) || !File.Exists(exportScript) || !File.Exists(runnerProgram)) return;

        using var document = JsonDocument.Parse(File.ReadAllText(manifestPath));
        var manifest = document.RootElement;
        check("preview manifest declares package schema", manifest.GetProperty("schema").GetString() == "developer-compatibility-preview-package/v1");
        check("preview manifest names canonical profile", manifest.GetProperty("canonicalInputProfile").GetProperty("path").GetString()
            == "docs/reports/phase0-canonical-input-profile-01131-current.json");
        var included = manifest.GetProperty("included").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
        var excluded = manifest.GetProperty("excluded").EnumerateArray().Select(x => x.GetString() ?? "").ToArray();
        check("preview package includes source, runner, export command, and notices",
            included.Any(x => x == "src/") && included.Any(x => x.StartsWith("runner/", StringComparison.Ordinal))
            && manifest.GetProperty("exportCommand").GetString() == "tools/community-preview/export-community-diagnostic.ps1"
            && included.Contains("LICENSE") && included.Contains("THIRD_PARTY_NOTICES.md"));
        check("preview package excludes private and licensed artifacts",
            excluded.Any(x => x.Contains("game", StringComparison.OrdinalIgnoreCase))
            && excluded.Any(x => x.Contains("Mod", StringComparison.OrdinalIgnoreCase))
            && excluded.Any(x => x.Contains("save", StringComparison.OrdinalIgnoreCase))
            && excluded.Any(x => x.Contains("private", StringComparison.OrdinalIgnoreCase)));

        var guide = File.ReadAllText(guidePath);
        check("preview guide documents profile, trust boundary, and local telemetry",
            guide.Contains("canonical-input profile", StringComparison.OrdinalIgnoreCase)
            && guide.Contains("operating-system sandbox", StringComparison.OrdinalIgnoreCase)
            && guide.Contains("no network", StringComparison.OrdinalIgnoreCase)
            && guide.Contains("Triage submission", StringComparison.Ordinal));
        check("preview guide names release gate evidence",
            guide.Contains("vertical slice", StringComparison.OrdinalIgnoreCase)
            && guide.Contains("known failure", StringComparison.OrdinalIgnoreCase)
            && guide.Contains("Core contract checks", StringComparison.OrdinalIgnoreCase));

        var form = File.ReadAllText(templatePath);
        check("preview Issue form collects profile, bundle, classification, and reproduction",
            form.Contains("id: profile", StringComparison.Ordinal)
            && form.Contains("id: bundle", StringComparison.Ordinal)
            && form.Contains("id: classification", StringComparison.Ordinal)
            && form.Contains("id: reproduction", StringComparison.Ordinal));
        check("preview Issue form distinguishes triage categories",
            form.Contains("collection", StringComparison.Ordinal)
            && form.Contains("reproduction", StringComparison.Ordinal)
            && form.Contains("classification", StringComparison.Ordinal)
            && form.Contains("needs-triage", StringComparison.Ordinal));

        var packageScriptText = File.ReadAllText(packageScript);
        check("preview package script keeps output under build and excludes artifacts",
            packageScriptText.Contains(".build", StringComparison.Ordinal)
            && packageScriptText.Contains("ReparsePoint", StringComparison.Ordinal)
            && packageScriptText.Contains("excluded artifacts", StringComparison.Ordinal));
        check("preview package script publishes a runner when none is supplied",
            packageScriptText.Contains("dotnet publish", StringComparison.OrdinalIgnoreCase)
            && packageScriptText.Contains("PublishSingleFile", StringComparison.OrdinalIgnoreCase));

        var runnerProgramText = File.ReadAllText(runnerProgram);
        check("preview runner discovers an unpacked package root",
            runnerProgramText.Contains("AppContext.BaseDirectory", StringComparison.Ordinal)
            && runnerProgramText.Contains("PREVIEW_PACKAGE_MANIFEST.json", StringComparison.Ordinal));
    }

    private static string FindRepositoryRoot()
    {
        foreach (var seed in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory })
        {
            for (var directory = new DirectoryInfo(Path.GetFullPath(seed)); directory is not null; directory = directory.Parent)
            {
                if (File.Exists(Path.Combine(directory.FullName, "GLOSSARY.md"))
                    && Directory.Exists(Path.Combine(directory.FullName, "docs", "preview")))
                    return directory.FullName;
            }
        }
        throw new DirectoryNotFoundException("Could not locate repository root.");
    }
}
