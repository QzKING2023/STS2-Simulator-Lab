namespace SimulatorLab.Core.Mods;

/// <summary>
/// Validates that worker evidence is written below the repository's controlled
/// build root and that existing path segments are not reparse points.
/// </summary>
public static class ModWorkerOutputBoundary
{
    public static IReadOnlyList<string> Validate(string allowedRoot, string outputPath)
    {
        var errors = new List<string>();
        if (string.IsNullOrWhiteSpace(allowedRoot) || string.IsNullOrWhiteSpace(outputPath))
        {
            errors.Add("worker output and allowed root are required.");
            return errors;
        }

        string root;
        string output;
        try
        {
            root = Path.GetFullPath(allowedRoot);
            output = Path.GetFullPath(outputPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
        {
            errors.Add("worker output path is invalid.");
            return errors;
        }

        var rootWithSeparator = root.EndsWith(Path.DirectorySeparatorChar)
            ? root
            : root + Path.DirectorySeparatorChar;
        if (!string.Equals(output, root, StringComparison.OrdinalIgnoreCase) &&
            !output.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("worker output must remain below the allowed root.");
            return errors;
        }

        var current = new DirectoryInfo(output);
        while (current is not null)
        {
            if (current.Exists && current.Attributes.HasFlag(FileAttributes.ReparsePoint))
                errors.Add($"worker output path contains a reparse point: {current.FullName}");
            if (string.Equals(current.FullName.TrimEnd(Path.DirectorySeparatorChar), root.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                break;
            current = current.Parent;
        }

        return errors;
    }
}
