namespace Advisor.Core.Rules;

/// <summary>Stable identifiers for the bounded rules implemented in T03.</summary>
public static class DiagnosticRuleIds
{
    public const string Predicate = "QRY-01";
    public const string ExistingCoverage = "IDX-02";
    public const string Blocking = "LOCK-01";
}

public static class DiagnosticRuleVersions
{
    public const string Version = "0.1";
}

public sealed record RuleReference(string Id, string Version);

/// <summary>Rule metadata mirrors reference/planning/rules.json for the bounded T03 scope.</summary>
public static class RuleCatalog
{
    public static RuleReference Qry01 { get; } =
        new(DiagnosticRuleIds.Predicate, DiagnosticRuleVersions.Version);

    public static RuleReference Idx02 { get; } =
        new(DiagnosticRuleIds.ExistingCoverage, DiagnosticRuleVersions.Version);

    public static RuleReference Lock01 { get; } =
        new(DiagnosticRuleIds.Blocking, DiagnosticRuleVersions.Version);

    public static IReadOnlyList<RuleReference> RewriteAndCoverage { get; } = [Qry01, Idx02];

    public static IReadOnlyList<RuleReference> Blocking { get; } = [Lock01];
}

/// <summary>Action codes match the reference oracle and M1 acceptance cases.</summary>
public static class DiagnosticActions
{
    public const string TestRewriteSuppressCoveredIndex = "test_rewrite_suppress_covered_index";
    public const string CompareRewriteAndIndexInLab = "compare_rewrite_and_index_in_lab";
    public const string InvestigateBlocking = "investigate_blocking";
    public const string CollectMoreEvidence = "collect_more_evidence";
    public const string ManualReview = "manual_review";
}
