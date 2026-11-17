using System.Text;

namespace SimulatorLab.Core.Mods;

public sealed record RuleExecutionResultV1(byte[]? RepairedBytes, string? StableCode, string? Message)
{
    public bool IsSuccess => RepairedBytes is not null && StableCode is null;
}

/// <summary>
/// Minimal clean-room executor for the harmless UTF-8 fixture seam. It applies
/// an explicit renamed-API rule to a synthetic text payload only; it does not
/// parse, rewrite, or repackage a real assembly.
/// </summary>
public static class ModCompatibilityRuleExecutorV1
{
    public static RuleExecutionResultV1 ApplyUtf8Fixture(ReadOnlyMemory<byte> source, ModCompatibilityRuleV1 rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        if (rule.Kind != ModCompatibilityIssueKindV1.RenamedApi)
            return new(null, "EXEC-001", "Only RenamedApi is supported by the harmless UTF-8 fixture executor.");
        if (string.IsNullOrEmpty(rule.SourceMember) || string.IsNullOrEmpty(rule.TargetMember))
            return new(null, "EXEC-002", "RenamedApi requires source and target members.");

        var sourceText = Encoding.UTF8.GetString(source.Span);
        if (!sourceText.Contains(rule.SourceMember, StringComparison.Ordinal))
            return new(null, "EXEC-003", "The harmless fixture does not contain the source member.");

        var repairedText = sourceText.Replace(rule.SourceMember, rule.TargetMember, StringComparison.Ordinal);
        return new(Encoding.UTF8.GetBytes(repairedText), null, null);
    }
}
