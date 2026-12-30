using System.Text.Json.Serialization;

namespace Advisor.Core.Rules;

/// <summary>
/// Read-only finding contract v1. Property names and members match
/// reference/contracts/finding.schema.json with no additional properties.
/// </summary>
public sealed record FindingRecord(
    [property: JsonPropertyName("schema_version")] int SchemaVersion,
    [property: JsonPropertyName("synthetic")] bool Synthetic,
    [property: JsonPropertyName("finding_id")] string FindingId,
    [property: JsonPropertyName("db_epoch")] string DbEpoch,
    [property: JsonPropertyName("window")] FindingWindow Window,
    [property: JsonPropertyName("rules")] IReadOnlyList<FindingRule> Rules,
    [property: JsonPropertyName("query_id")] long QueryId,
    [property: JsonPropertyName("plan_ids")] IReadOnlyList<long> PlanIds,
    [property: JsonPropertyName("evidence")] IReadOnlyList<FindingEvidence> Evidence,
    [property: JsonPropertyName("exposure_points")] double? ExposurePoints,
    [property: JsonPropertyName("grade")] string Grade,
    [property: JsonPropertyName("review_status")] string ReviewStatus,
    [property: JsonPropertyName("proposed_test")] string ProposedTest,
    [property: JsonPropertyName("reason_to_abstain")] string ReasonToAbstain,
    [property: JsonPropertyName("alternative")] string Alternative,
    [property: JsonPropertyName("risk")] string Risk,
    [property: JsonPropertyName("validation")] IReadOnlyList<string> Validation,
    [property: JsonPropertyName("outcome_id")] string? OutcomeId,
    [property: JsonPropertyName("can_execute")] bool CanExecute);

public sealed record FindingWindow(
    [property: JsonPropertyName("start_utc")] string StartUtc,
    [property: JsonPropertyName("end_utc")] string EndUtc,
    [property: JsonPropertyName("complete")] bool Complete);

public sealed record FindingRule(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("version")] string Version);

public sealed record FindingEvidence(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("kind")] string Kind,
    [property: JsonPropertyName("source")] string Source,
    [property: JsonPropertyName("statement")] string Statement);

public static class EvidenceKinds
{
    public const string Observed = "observed";
    public const string Estimated = "estimated";
    public const string Inferred = "inferred";
    public const string Unavailable = "unavailable";
}

public static class FindingGrades
{
    public const string Clue = "clue";
    public const string Corroborated = "corroborated";
    public const string LabVerified = "lab_verified";
}

public static class ReviewStatuses
{
    public const string Open = "open";
}
