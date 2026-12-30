namespace Advisor.Core.Rules;

public sealed class DiagnosticValidationException : Exception
{
    public DiagnosticValidationException(string message)
        : base(message)
    {
    }

    public DiagnosticValidationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// Pre-bound diagnostic features for one synthetic query. Nullable members distinguish
/// missing metadata (abstain and request evidence) from explicitly false semantics.
/// </summary>
public sealed record DiagnosticCase
{
    public long QueryId { get; init; }

    public long? ObjectId { get; init; }

    public bool? CatalogComplete { get; init; }

    public bool? SchemaCurrent { get; init; }

    public bool? EligibleRowstore { get; init; }

    public bool? Bound { get; init; }

    public bool? AccessCostConfirmed { get; init; }

    public bool? ResidualYear { get; init; }

    public bool? UtcDatetime2 { get; init; }

    public bool? ValidatedYearDomain { get; init; }

    public bool? BlockingEvidence { get; init; }

    public IReadOnlyList<int>? ClusteredKey { get; init; }

    public int? EqualityColumn { get; init; }

    public int? RangeColumn { get; init; }

    public IReadOnlyList<int>? Projection { get; init; }

    public IReadOnlyList<ExistingIndexDefinition>? Indexes { get; init; }

    public IReadOnlyDictionary<string, string>? Evidence { get; init; }
}

/// <summary>
/// A supplied catalog index definition. Nullable metadata is treated as incomplete,
/// never as equivalent coverage.
/// </summary>
public sealed record ExistingIndexDefinition
{
    public string? Name { get; init; }

    public IReadOnlyList<int>? Keys { get; init; }

    public IReadOnlyList<int>? Includes { get; init; }

    public bool? Enabled { get; init; }

    public bool? Filtered { get; init; }

    public bool? Hypothetical { get; init; }

    public bool? Unique { get; init; }

    public bool? PrimaryKey { get; init; }

    public bool? IsClustered { get; init; }

    public string? FilterDefinition { get; init; }
}

public enum DiagnosticConfidence
{
    Low,
    Medium,
    High,
}

public sealed record ReasoningStep(
    string RuleId,
    string Statement,
    IReadOnlyList<string> EvidenceIds);

public sealed record ProposedAction(
    string Kind,
    string Description,
    bool RequiresLab,
    bool CanExecute,
    IReadOnlyList<string> EvidenceIds);

public sealed record WithheldAction(
    string Kind,
    string Description,
    string Reason,
    IReadOnlyList<string> EvidenceIds);

/// <summary>Bounded additive rowstore index alternative for lab comparison only.</summary>
public sealed record IndexCandidate(
    IReadOnlyList<int> Keys,
    IReadOnlyList<int> Includes,
    bool Filtered,
    bool Unique,
    bool CanExecute);

public sealed class DiagnosticFinding
{
    internal DiagnosticFinding(
        FindingRecord finding,
        string action,
        DiagnosticConfidence confidence,
        IReadOnlyList<ReasoningStep> reasoning,
        IReadOnlyList<string> limitations,
        IReadOnlyList<ProposedAction> proposedActions,
        IReadOnlyList<WithheldAction> withheldActions,
        DateRangeRewrite? rewrite,
        IndexCoverageAnalysis? indexAnalysis,
        IReadOnlyList<IndexCandidate> indexCandidates)
    {
        Finding = finding;
        Action = action;
        Confidence = confidence;
        Reasoning = reasoning;
        Limitations = limitations;
        ProposedActions = proposedActions;
        WithheldActions = withheldActions;
        Rewrite = rewrite;
        IndexAnalysis = indexAnalysis;
        IndexCandidates = indexCandidates;
    }

    /// <summary>Read-only finding record that maps onto reference/contracts/finding.schema.json.</summary>
    public FindingRecord Finding { get; }

    public string Action { get; }

    public DiagnosticConfidence Confidence { get; }

    public IReadOnlyList<ReasoningStep> Reasoning { get; }

    public IReadOnlyList<string> Limitations { get; }

    public IReadOnlyList<ProposedAction> ProposedActions { get; }

    public IReadOnlyList<WithheldAction> WithheldActions { get; }

    public DateRangeRewrite? Rewrite { get; }

    public IndexCoverageAnalysis? IndexAnalysis { get; }

    public IReadOnlyList<IndexCandidate> IndexCandidates { get; }
}
