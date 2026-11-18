using System.Collections.ObjectModel;

namespace SimulatorLab.Core.Mods;

/// <summary>
/// The normalized decision made at the preflight boundary.  A report is
/// consumable only when it is profile-valid and has a Ready or Repaired
/// outcome; every other outcome is retained as an explicit stop.
/// </summary>
public sealed record ModCompatibilityClassificationV1(
    ModCompatibilityOutcomeV1 Outcome,
    bool CanContinue,
    string StableCode,
    string Message,
    IReadOnlyList<string> Errors,
    string? ReproductionInput,
    string? EvidencePath,
    string? FollowUpScope)
{
    public bool IsSuccessful => Outcome is ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired;
    public bool IsLoadable => CanContinue;
    public bool IsTerminalStop => !CanContinue;

    public static ModCompatibilityClassificationV1 Blocked(
        string code,
        string message,
        IEnumerable<string>? errors = null) =>
        new(
            ModCompatibilityOutcomeV1.Blocked,
            false,
            code,
            message,
            new ReadOnlyCollection<string>((errors ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray()),
            null,
            null,
            null);
}

/// <summary>
/// Fail-closed classifier for profile-bound compatibility preflight reports.
/// This class never loads or rewrites a Mod; it only validates the report and
/// decides whether the next runner boundary may consume it.
/// </summary>
public static class ModCompatibilityClassifierV1
{
    public const string ReadyCode = "PREFLIGHT-READY-001";
    public const string RepairedCode = "PREFLIGHT-REPAIRED-001";
    public const string UnsupportedCode = "PREFLIGHT-UNSUPPORTED-001";
    public const string RuntimeFailureCode = "PREFLIGHT-RUNTIME-001";
    public const string BlockedCode = "PREFLIGHT-BLOCKED-001";
    public const string MissingReportCode = "PREFLIGHT-BLOCKED-002";
    public const string MissingProfileCode = "PREFLIGHT-BLOCKED-003";
    public const string InvalidSuccessCode = "PREFLIGHT-RUNTIME-INVALID-001";
    public const string UnknownOutcomeCode = "PREFLIGHT-RUNTIME-UNKNOWN-001";

    /// <summary>
    /// Classifies a report against the canonical profile.  Null reports and
    /// profiles are environment blocks.  A malformed successful report is
    /// downgraded to RuntimeFailure, so it can never enter a runner by merely
    /// declaring Ready or Repaired.
    /// </summary>
    public static ModCompatibilityClassificationV1 Classify(
        ModCompatibilityPreflightV1? report,
        CanonicalInputProfileV1? profile)
    {
        if (report is null)
            return ModCompatibilityClassificationV1.Blocked(
                MissingReportCode,
                "No compatibility preflight report was supplied.");
        if (profile is null)
            return ModCompatibilityClassificationV1.Blocked(
                MissingProfileCode,
                "A canonical profile is required before compatibility preflight can continue.");

        List<string> errors;
        try
        {
            errors = report.Validate(profile);
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NullReferenceException)
        {
            return new(
                ModCompatibilityOutcomeV1.RuntimeFailure,
                false,
                InvalidSuccessCode,
                "Compatibility preflight report validation failed.",
                [ex.GetType().Name + ": " + ex.Message],
                null,
                null,
                null);
        }

        var normalizedErrors = errors
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        var declared = report.Outcome;
        if (declared is not (ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired or
            ModCompatibilityOutcomeV1.Unsupported or ModCompatibilityOutcomeV1.RuntimeFailure or
            ModCompatibilityOutcomeV1.Blocked))
        {
            return new(
                ModCompatibilityOutcomeV1.RuntimeFailure,
                false,
                UnknownOutcomeCode,
                "Compatibility preflight report has an unknown outcome.",
                normalizedErrors,
                null,
                null,
                null);
        }

        if (declared is ModCompatibilityOutcomeV1.Ready or ModCompatibilityOutcomeV1.Repaired)
        {
            if (normalizedErrors.Length > 0)
            {
                return new(
                    ModCompatibilityOutcomeV1.RuntimeFailure,
                    false,
                    InvalidSuccessCode,
                    "A Ready or Repaired report failed profile-bound validation.",
                    normalizedErrors,
                    null,
                    null,
                    null);
            }

            var successCode = declared == ModCompatibilityOutcomeV1.Ready ? ReadyCode : RepairedCode;
            return new(
                declared,
                true,
                successCode,
                declared == ModCompatibilityOutcomeV1.Ready
                    ? "Compatibility preflight is ready for the runner."
                    : "Compatibility preflight produced a validated repaired copy for the runner.",
                [],
                null,
                null,
                null);
        }

        var issue = (report.Issues ?? [])
            .Where(x => !string.IsNullOrWhiteSpace(x.StableCode))
            .OrderBy(x => x.IssueId, StringComparer.Ordinal)
            .FirstOrDefault();
        var fallbackCode = declared switch
        {
            ModCompatibilityOutcomeV1.Unsupported => UnsupportedCode,
            ModCompatibilityOutcomeV1.RuntimeFailure => RuntimeFailureCode,
            ModCompatibilityOutcomeV1.Blocked => BlockedCode,
            _ => UnknownOutcomeCode,
        };
        var stableCode = issue?.StableCode ?? fallbackCode;
        var message = issue?.Message
            ?? declared switch
            {
                ModCompatibilityOutcomeV1.Unsupported => "Compatibility preflight cannot model this input.",
                ModCompatibilityOutcomeV1.RuntimeFailure => "Compatibility preflight encountered a runtime failure.",
                ModCompatibilityOutcomeV1.Blocked => "Compatibility preflight was blocked by the environment.",
                _ => "Compatibility preflight stopped.",
            };
        return new(
            declared,
            false,
            stableCode,
            message,
            normalizedErrors,
            issue?.ReproductionInput,
            issue?.EvidencePath,
            issue?.FollowUpScope);
    }

    public static ModCompatibilityClassificationV1 Classify(
        ModCompatibilityPreflightV1? report) => Classify(report, null);

    public static bool CanContinue(
        ModCompatibilityPreflightV1? report,
        CanonicalInputProfileV1? profile) => Classify(report, profile).CanContinue;

    public static bool CanContinue(ModCompatibilityPreflightV1? report) => Classify(report).CanContinue;

    public static bool IsLoadable(
        ModCompatibilityPreflightV1? report,
        CanonicalInputProfileV1? profile) => CanContinue(report, profile);

    public static List<string> ValidateForRunner(
        ModCompatibilityPreflightV1? report,
        CanonicalInputProfileV1? profile)
    {
        var classification = Classify(report, profile);
        var errors = classification.Errors.ToList();
        if (!classification.CanContinue)
            errors.Insert(0, $"{classification.StableCode}: {classification.Message}");
        return errors;
    }
}

public static class ModCompatibilityPreflightClassifierExtensions
{
    public static ModCompatibilityClassificationV1 Classify(
        this ModCompatibilityPreflightV1 report,
        CanonicalInputProfileV1 profile) =>
        ModCompatibilityClassifierV1.Classify(report, profile);

    public static bool CanContinue(
        this ModCompatibilityPreflightV1 report,
        CanonicalInputProfileV1 profile) =>
        ModCompatibilityClassifierV1.CanContinue(report, profile);
}
