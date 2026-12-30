using System.Globalization;
using Advisor.Core.Workload;

namespace Advisor.Core.Rules;

/// <summary>
/// Offline, deterministic T03 diagnostic engine for the bounded pre-bound QRY-01 and
/// IDX-02 decisions. It has no database connection, model provider or execution authority.
/// </summary>
public static class DiagnosticEngine
{
    public static DiagnosticFinding? Analyze(
        WorkloadAnalysis analysis,
        long queryId,
        DiagnosticCase? diagnosticCase = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        if (diagnosticCase is not null && diagnosticCase.QueryId != queryId)
        {
            throw new DiagnosticValidationException(
                $"Diagnostic case is bound to query {diagnosticCase.QueryId}, not query {queryId}.");
        }

        var summary = analysis.FindQuery(queryId);
        if (summary is null)
        {
            return null;
        }

        return Evaluate(analysis, summary, diagnosticCase);
    }

    public static IReadOnlyList<DiagnosticFinding> AnalyzeAll(
        WorkloadAnalysis analysis,
        IReadOnlyDictionary<long, DiagnosticCase>? cases = null)
    {
        ArgumentNullException.ThrowIfNull(analysis);
        var findings = new List<DiagnosticFinding>(analysis.Queries.Count);
        foreach (var summary in analysis.Queries)
        {
            DiagnosticCase? diagnosticCase = null;
            cases?.TryGetValue(summary.QueryId, out diagnosticCase);
            findings.Add(Evaluate(analysis, summary, diagnosticCase));
        }

        return findings.AsReadOnly();
    }

    private static DiagnosticFinding Evaluate(
        WorkloadAnalysis analysis,
        QueryWorkloadSummary summary,
        DiagnosticCase? diagnosticCase)
    {
        var repeats = summary.RegularIntervalIds.Count;
        var detection = diagnosticCase is null ? null : DetectPredicate(diagnosticCase);
        var indexAnalysis = TryAnalyzeIndexes(diagnosticCase, out var indexMetadataIssue);

        var evidence = BuildEvidence(summary, diagnosticCase, detection, indexAnalysis);

        string action;
        string reasonToAbstain;
        var manualReasons = new List<string>();
        var missingReasons = new List<string>();
        var reasoning = new List<ReasoningStep>();
        var limitations = new List<string>
        {
            "This bounded rule handles only the pre-bound YEAR(column) = @year UTC datetime2 pattern and does not parse arbitrary customer SQL.",
            "No measured performance improvement is claimed; synthetic workload values describe observed exposure only.",
        };
        var proposedActions = new List<ProposedAction>();
        var withheldActions = new List<WithheldAction>();
        var indexCandidates = new List<IndexCandidate>();

        if (diagnosticCase?.BlockingEvidence == true)
        {
            action = DiagnosticActions.InvestigateBlocking;
            reasonToAbstain =
                "Blocking evidence takes precedence; do not propose a rewrite or index until the blocking chain is investigated.";
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Blocking,
                "The input case supplies blocking evidence, so the LOCK-01 override applies before QRY-01 and IDX-02.",
                ["E5", "E1"]));
            limitations.Add(
                "Only a blocking evidence flag was supplied; a contemporaneous lock chain or XE capture is required to name a transaction owner.");
            proposedActions.Add(new ProposedAction(
                "investigate_blocking",
                "Trace the blocking chain and transaction owner before testing any rewrite or index change.",
                RequiresLab: false,
                CanExecute: false,
                ["E5", "E1"]));
            withheldActions.Add(new WithheldAction(
                "rewrite_and_index_recommendation",
                "Testing a date-range rewrite or comparing index alternatives.",
                "Blocking evidence takes precedence over predicate and coverage decisions.",
                ["E5"]));
        }
        else if (diagnosticCase is null)
        {
            action = DiagnosticActions.CollectMoreEvidence;
            reasonToAbstain =
                $"Insufficient evidence: no bound diagnostic features or catalog snapshot were supplied for query {summary.QueryId}.";
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                "QRY-01 cannot evaluate a date predicate because no bound predicate features were supplied.",
                ["E3"]));
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.ExistingCoverage,
                "IDX-02 cannot evaluate existing coverage because no catalog snapshot was supplied.",
                ["E2"]));
            limitations.Add("No rewrite or index recommendation is emitted until bound predicate and catalog evidence are captured.");
            proposedActions.Add(new ProposedAction(
                "collect_evidence",
                "Capture bound predicate features, UTC date semantics, a fresh catalog snapshot and repeated access cost for this query.",
                RequiresLab: false,
                CanExecute: false,
                ["E2", "E3", "E4"]));
            withheldActions.Add(new WithheldAction(
                "rewrite_and_index_recommendation",
                "Proposing a rewrite or an index from exposure alone.",
                "Exposure does not establish the predicate shape, catalog coverage or access cost.",
                ["E1", "E2", "E3"]));
        }
        else if (repeats < 2)
        {
            action = DiagnosticActions.CollectMoreEvidence;
            reasonToAbstain =
                $"Insufficient evidence: only {repeats} regular interval(s) are available; at least two are required.";
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                $"Only {repeats} regular interval(s) were observed; repeated regular calls across at least two intervals are required before testing a rewrite.",
                ["E1"]));
            limitations.Add("A single interval cannot establish repeated regular cost for this bounded rule.");
            proposedActions.Add(new ProposedAction(
                "collect_evidence",
                "Capture at least one more complete regular interval for this query.",
                RequiresLab: false,
                CanExecute: false,
                ["E1"]));
            withheldActions.Add(new WithheldAction(
                "rewrite_and_index_recommendation",
                "Proposing a rewrite or index alternative.",
                "Repeated regular intervals are not yet available.",
                ["E1"]));
        }
        else if (!analysis.Window.Complete)
        {
            action = DiagnosticActions.CollectMoreEvidence;
            reasonToAbstain =
                "Insufficient evidence: the workload window is incomplete, so the diagnostic population is not confirmed.";
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                "The workload window is marked incomplete; diagnostic advice waits for complete interval coverage.",
                ["E1"]));
            limitations.Add("Incomplete window coverage suppresses the priority score and withholds rewrite/index advice.");
            proposedActions.Add(new ProposedAction(
                "collect_evidence",
                "Collect complete interval coverage for the requested UTC window.",
                RequiresLab: false,
                CanExecute: false,
                ["E1"]));
            withheldActions.Add(new WithheldAction(
                "rewrite_and_index_recommendation",
                "Proposing a rewrite or index alternative from an incomplete window.",
                "The captured population is incomplete.",
                ["E1"]));
        }
        else if (diagnosticCase.AccessCostConfirmed != true)
        {
            action = DiagnosticActions.CollectMoreEvidence;
            reasonToAbstain = diagnosticCase.AccessCostConfirmed == false
                ? "Insufficient evidence: access cost is not confirmed for this access path."
                : "Insufficient evidence: access cost confirmation is missing for this access path.";
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                "The bounded rule requires confirmed access cost before recommending a rewrite test.",
                ["E1"]));
            proposedActions.Add(new ProposedAction(
                "collect_evidence",
                "Confirm access cost from repeated regular executions and a bound compiled shape.",
                RequiresLab: false,
                CanExecute: false,
                ["E1", "E4"]));
            withheldActions.Add(new WithheldAction(
                "rewrite_and_index_recommendation",
                "Proposing a rewrite or index alternative without confirmed access cost.",
                "Access cost is not confirmed.",
                ["E1", "E4"]));
        }
        else
        {
            var missingMetadata = FindMissingMetadata(diagnosticCase);
            if (missingMetadata.Count > 0)
            {
                action = DiagnosticActions.CollectMoreEvidence;
                reasonToAbstain =
                    $"Insufficient evidence: required diagnostic metadata is missing ({string.Join(", ", missingMetadata)}).";
                AddMissingMetadataReasoning(reasoning, diagnosticCase, missingMetadata);
                proposedActions.Add(new ProposedAction(
                    "collect_evidence",
                    $"Capture the missing pre-bound metadata: {string.Join(", ", missingMetadata)}.",
                    RequiresLab: false,
                    CanExecute: false,
                    ["E2", "E3"]));
                withheldActions.Add(new WithheldAction(
                    "rewrite_and_index_recommendation",
                    "Proposing a rewrite or index alternative while required metadata is unknown.",
                    "Missing metadata is treated as unknown, not as a safe default.",
                    ["E2", "E3"]));
            }
            else
            {
                CollectFalseFlagReasons(diagnosticCase, manualReasons);
                if (diagnosticCase.EqualityColumn == diagnosticCase.RangeColumn)
                {
                    manualReasons.Add("Equality and range columns must be distinct.");
                }

                if (manualReasons.Count > 0)
                {
                    action = DiagnosticActions.ManualReview;
                    reasonToAbstain =
                        $"Manual review required: {string.Join(" ", manualReasons)}";
                    AddManualReasoning(reasoning, diagnosticCase, manualReasons);
                    limitations.Add(
                        "Catalog staleness or unresolved date semantics require manual review; a safe rewrite or equivalent index was not assumed.");
                    proposedActions.Add(new ProposedAction(
                        "manual_review",
                        "Resolve the stale catalog or ambiguous date semantics before considering a rewrite or index change.",
                        RequiresLab: false,
                        CanExecute: false,
                        ["E2", "E3"]));
                    withheldActions.Add(new WithheldAction(
                        "rewrite_and_index_recommendation",
                        "Guessing a rewrite boundary or treating an unverified index as equivalent.",
                        string.Join(" ", manualReasons),
                        ["E2", "E3"]));
                }
                else if (diagnosticCase.Projection is null
                    || diagnosticCase.ClusteredKey is null
                    || diagnosticCase.Indexes is null
                    || diagnosticCase.EqualityColumn is null
                    || diagnosticCase.RangeColumn is null)
                {
                    action = DiagnosticActions.CollectMoreEvidence;
                    reasonToAbstain =
                        "Insufficient evidence: catalog column roles, projection, clustered key or index list are incomplete.";
                    reasoning.Add(new ReasoningStep(
                        DiagnosticRuleIds.ExistingCoverage,
                        "IDX-02 cannot compare ordered keys, included columns and implicit clustered keys without a complete catalog snapshot.",
                        ["E2"]));
                    proposedActions.Add(new ProposedAction(
                        "collect_evidence",
                        "Capture a fresh complete catalog snapshot with keys, includes, clustered key, projection and column roles.",
                        RequiresLab: false,
                        CanExecute: false,
                        ["E2"]));
                    withheldActions.Add(new WithheldAction(
                        "rewrite_and_index_recommendation",
                        "Comparing existing index coverage from partial catalog metadata.",
                        "Catalog metadata is incomplete.",
                        ["E2"]));
                }
                else if (indexMetadataIssue is not null)
                {
                    action = DiagnosticActions.CollectMoreEvidence;
                    reasonToAbstain = $"Insufficient evidence: {indexMetadataIssue}";
                    reasoning.Add(new ReasoningStep(
                        DiagnosticRuleIds.ExistingCoverage,
                        $"IDX-02 cannot establish existing coverage: {indexMetadataIssue}",
                        ["E2"]));
                    proposedActions.Add(new ProposedAction(
                        "collect_evidence",
                        "Capture complete status, key and included-column metadata for every supplied index.",
                        RequiresLab: false,
                        CanExecute: false,
                        ["E2"]));
                    withheldActions.Add(new WithheldAction(
                        "rewrite_and_index_recommendation",
                        "Treating an incomplete index definition as equivalent coverage.",
                        indexMetadataIssue,
                        ["E2"]));
                }
                else if (detection is not { IsSupported: true })
                {
                    action = DiagnosticActions.ManualReview;
                    var detectionReasons = detection?.Reasons ?? ["Predicate features were not established."];
                    reasonToAbstain =
                        $"Manual review required: {string.Join(" ", detectionReasons)}";
                    reasoning.Add(new ReasoningStep(
                        DiagnosticRuleIds.Predicate,
                        $"QRY-01 did not match the bounded supported pattern: {string.Join(" ", detectionReasons)}",
                        ["E3"]));
                    limitations.Add(
                        "The predicate does not match the bounded YEAR(UTC datetime2) pattern, so no rewrite was generated.");
                    proposedActions.Add(new ProposedAction(
                        "manual_review",
                        "Review the predicate shape and date semantics manually; do not guess a rewrite.",
                        RequiresLab: false,
                        CanExecute: false,
                        ["E3"]));
                    withheldActions.Add(new WithheldAction(
                        "rewrite_and_index_recommendation",
                        "Generating a date-range rewrite for an unsupported predicate shape.",
                        string.Join(" ", detectionReasons),
                        ["E3"]));
                }
                else
                {
                    var coverage = indexAnalysis!;
                    var rewrite = detection.Rewrite!;
                    var equalityColumn = diagnosticCase.EqualityColumn!.Value;
                    var rangeColumn = diagnosticCase.RangeColumn!.Value;

                    reasoning.Add(new ReasoningStep(
                        DiagnosticRuleIds.Predicate,
                        $"QRY-01 detected a bound YEAR residual on UTC datetime2 column {rangeColumn} with validated year domain 1..9998; a typed half-open UTC range rewrite is available.",
                        ["E3"]));

                    if (coverage.HasCoveringSupport)
                    {
                        action = DiagnosticActions.TestRewriteSuppressCoveredIndex;
                        var supporting = coverage.SupportingIndexes[0];
                        reasonToAbstain =
                            "Do not propose a second covering index. The required ordered prefix and payload are present.";
                        reasoning.Add(new ReasoningStep(
                            DiagnosticRuleIds.ExistingCoverage,
                            $"IDX-02 found existing index {DescribeIndex(supporting)} with ordered prefix ({equalityColumn}, {rangeColumn}) and leaf coverage of projection [{string.Join(", ", coverage.Projection)}]; a duplicate covering index is suppressed.",
                            ["E2"]));
                        limitations.Add("A duplicate covering index was withheld; do not create it without new evidence.");
                        proposedActions.Add(new ProposedAction(
                            "test_rewrite",
                            "Test a typed half-open UTC date range on the existing index.",
                            RequiresLab: true,
                            CanExecute: false,
                            ["E1", "E2", "E3"]));
                        withheldActions.Add(new WithheldAction(
                            "add_covering_index",
                            "Creating a second covering index on the same ordered prefix and payload.",
                            "An ordinary enabled, unfiltered, non-hypothetical covering index already supplies the required prefix and leaf coverage.",
                            ["E2"]));
                    }
                    else
                    {
                        action = DiagnosticActions.CompareRewriteAndIndexInLab;
                        reasonToAbstain = coverage.Indexes.Count == 0
                            ? "No existing index was supplied for the required ordered prefix and projection; compare the rewrite alone with additive index alternatives in a lab."
                            : $"No enabled, unfiltered existing index supports both the ordered prefix ({equalityColumn}, {rangeColumn}) and the full projection; compare the rewrite alone with additive index alternatives in a lab.";
                        var rejectionSummary = coverage.Indexes.Count == 0
                            ? "No existing index definitions were supplied."
                            : string.Join(
                                " ",
                                coverage.Indexes.Select(index =>
                                    $"{DescribeIndex(index)}: {string.Join(" ", index.RejectionReasons)}"));
                        reasoning.Add(new ReasoningStep(
                            DiagnosticRuleIds.ExistingCoverage,
                            $"IDX-02 did not find equivalent existing coverage. {rejectionSummary}",
                            ["E2"]));

                        indexCandidates.AddRange(BuildIndexCandidates(
                            equalityColumn,
                            rangeColumn,
                            coverage.Projection,
                            coverage.ClusteredKey));

                        proposedActions.Add(new ProposedAction(
                            "test_rewrite",
                            "Test the typed half-open UTC date-range rewrite alone on an isolated copy.",
                            RequiresLab: true,
                            CanExecute: false,
                            ["E1", "E2", "E3"]));
                        foreach (var candidate in indexCandidates)
                        {
                            proposedActions.Add(new ProposedAction(
                                "compare_index_candidate",
                                $"Compare an additive unfiltered nonunique rowstore index with keys [{string.Join(", ", candidate.Keys)}] and includes [{string.Join(", ", candidate.Includes)}] against the rewrite alone on an isolated copy.",
                                RequiresLab: true,
                                CanExecute: false,
                                ["E2"]));
                        }

                        withheldActions.Add(new WithheldAction(
                            "automatic_index_creation",
                            "Creating an additive index automatically.",
                            "Index alternatives require an isolated lab comparison, write-cost review and DBA approval; no DDL is executed.",
                            ["E2"]));
                        limitations.Add("Index candidates are structural lab alternatives only and are not executable DDL.");
                        if (coverage.Indexes.Count > 0)
                        {
                            limitations.Add(
                                $"Existing index alternatives were not equivalent: {rejectionSummary}");
                        }
                    }

                    limitations.Add("Actual operator counters were not captured; compiled plans alone cannot prove actual row counts.");
                    limitations.Add("Index write, storage and concurrency effects were not measured.");
                    limitations.Add("Year 9999 and NULL-year policy require explicit application validation.");
                }
            }
        }

        var grade = DetermineGrade(action, repeats, analysis.Window.Complete);
        var confidence = DetermineConfidence(action);
        var rules = action == DiagnosticActions.InvestigateBlocking
            ? RuleCatalog.Blocking
            : RuleCatalog.RewriteAndCoverage;

        var contractFields = BuildContractText(action);
        var findingId = $"{analysis.DbEpoch}-q{summary.QueryId}-1";
        var contract = new FindingRecord(
            SchemaVersion: 1,
            Synthetic: true,
            FindingId: findingId,
            DbEpoch: analysis.DbEpoch,
            Window: new FindingWindow(
                FormatUtc(analysis.Window.StartUtc),
                FormatUtc(analysis.Window.EndUtc),
                analysis.Window.Complete),
            Rules: rules
                .Select(rule => new FindingRule(rule.Id, rule.Version))
                .ToArray(),
            QueryId: summary.QueryId,
            PlanIds: summary.PlanIds.ToArray(),
            Evidence: evidence,
            ExposurePoints: summary.ExposurePoints,
            Grade: grade,
            ReviewStatus: ReviewStatuses.Open,
            ProposedTest: contractFields.ProposedTest,
            ReasonToAbstain: reasonToAbstain,
            Alternative: contractFields.Alternative,
            Risk: contractFields.Risk,
            Validation: contractFields.Validation,
            OutcomeId: null,
            CanExecute: false);

        var finalRewrite = action is DiagnosticActions.TestRewriteSuppressCoveredIndex
            or DiagnosticActions.CompareRewriteAndIndexInLab
            ? detection?.Rewrite
            : null;

        return new DiagnosticFinding(
            contract,
            action,
            confidence,
            reasoning.AsReadOnly(),
            limitations.Distinct(StringComparer.Ordinal).ToArray(),
            proposedActions.AsReadOnly(),
            withheldActions.AsReadOnly(),
            finalRewrite,
            indexAnalysis,
            indexCandidates.AsReadOnly());
    }

    private static DatePredicateDetection? DetectPredicate(DiagnosticCase diagnosticCase)
    {
        if (diagnosticCase.ResidualYear is null
            || diagnosticCase.UtcDatetime2 is null
            || diagnosticCase.ValidatedYearDomain is null
            || diagnosticCase.Bound is null
            || diagnosticCase.RangeColumn is null)
        {
            return null;
        }

        var feature = new DatePredicateFeature
        {
            Pattern = diagnosticCase.ResidualYear == true
                ? DatePredicatePattern.YearEquals
                : DatePredicatePattern.None,
            ColumnId = diagnosticCase.RangeColumn,
            ColumnType = diagnosticCase.UtcDatetime2 == true
                ? TemporalColumnType.DateTime2
                : TemporalColumnType.Other,
            DateTime2Scale = 0,
            Semantics = diagnosticCase.UtcDatetime2 == true
                ? DateSemantics.Utc
                : DateSemantics.Local,
            IsBoundParameter = diagnosticCase.Bound == true,
            ParameterName = "@year",
            YearDomain = diagnosticCase.ValidatedYearDomain == true
                ? YearDomainSupport.ValidatedSupported
                : YearDomainSupport.Unvalidated,
        };

        return DatePredicateDetector.Detect(feature);
    }

    private static IndexCoverageAnalysis? TryAnalyzeIndexes(
        DiagnosticCase? diagnosticCase,
        out string? metadataIssue)
    {
        metadataIssue = null;
        if (diagnosticCase?.EqualityColumn is not int equalityColumn
            || diagnosticCase.RangeColumn is not int rangeColumn
            || diagnosticCase.Projection is null
            || diagnosticCase.ClusteredKey is null
            || diagnosticCase.Indexes is null)
        {
            return null;
        }

        var analysis = IndexCoverageAnalyzer.Analyze(
            equalityColumn,
            rangeColumn,
            diagnosticCase.Projection,
            diagnosticCase.ClusteredKey,
            diagnosticCase.Indexes);

        if (analysis.HasIncompleteIndexMetadata)
        {
            var incomplete = analysis.Indexes
                .Where(index => !index.MetadataComplete)
                .Select(index => $"index {DescribeIndexLabel(index)} is missing {string.Join(", ", index.RejectionReasons)}")
                .ToArray();
            metadataIssue = $"Index metadata is incomplete: {string.Join("; ", incomplete)}";
        }

        return analysis;
    }

    private static List<FindingEvidence> BuildEvidence(
        QueryWorkloadSummary summary,
        DiagnosticCase? diagnosticCase,
        DatePredicateDetection? detection,
        IndexCoverageAnalysis? indexAnalysis)
    {
        var evidence = new List<FindingEvidence>();

        var intervalText = summary.RegularIntervalIds.Count == 1 ? "interval" : "intervals";
        var runtimeStatement = summary.Regular.Calls == 0
            ? $"No regular calls were recorded for query {summary.QueryId}; aborted or failed executions remain separate."
            : $"{summary.Regular.Calls.ToString("N0", CultureInfo.InvariantCulture)} regular calls and {FormatCount(summary.Regular.ReadPages, "logical page read")} across {summary.RegularIntervalIds.Count} synthetic {intervalText}.";
        evidence.Add(new FindingEvidence(
            "E1",
            EvidenceKinds.Observed,
            "fixture runtime",
            runtimeStatement));

        evidence.Add(BuildCatalogEvidence(summary.QueryId, diagnosticCase, indexAnalysis));

        if (diagnosticCase is null)
        {
            evidence.Add(new FindingEvidence(
                "E3",
                EvidenceKinds.Unavailable,
                "fixture predicate and compiled shape",
                $"No bound predicate features were supplied for query {summary.QueryId}."));
        }
        else if (diagnosticCase.ResidualYear is null
            || diagnosticCase.UtcDatetime2 is null
            || diagnosticCase.ValidatedYearDomain is null
            || diagnosticCase.Bound is null)
        {
            var missing = new List<string>();
            if (diagnosticCase.ResidualYear is null) missing.Add("residual_year");
            if (diagnosticCase.UtcDatetime2 is null) missing.Add("utc_datetime2");
            if (diagnosticCase.ValidatedYearDomain is null) missing.Add("validated_year_domain");
            if (diagnosticCase.Bound is null) missing.Add("bound");
            evidence.Add(new FindingEvidence(
                "E3",
                EvidenceKinds.Unavailable,
                "fixture predicate and compiled shape",
                $"Predicate metadata is incomplete: {string.Join(", ", missing)} missing."));
        }
        else if (detection is { IsSupported: true } && detection.Predicate?.ColumnId is int columnId)
        {
            evidence.Add(new FindingEvidence(
                "E3",
                EvidenceKinds.Inferred,
                "fixture predicate and compiled shape",
                $"Bound YEAR residual on UTC datetime2 column {columnId} with validated year domain 1..9998 is a candidate for a typed half-open UTC range."));
        }
        else
        {
            var reasons = detection?.Reasons ?? ["Predicate features were not established."];
            evidence.Add(new FindingEvidence(
                "E3",
                EvidenceKinds.Inferred,
                "fixture predicate and compiled shape",
                $"The supplied predicate features do not establish the bounded pattern: {string.Join(" ", reasons)}"));
        }

        evidence.Add(new FindingEvidence(
            "E4",
            EvidenceKinds.Unavailable,
            "actual operator counters",
            "Actual rows read at this access operator have not been captured."));

        if (diagnosticCase?.BlockingEvidence == true)
        {
            evidence.Add(new FindingEvidence(
                "E5",
                EvidenceKinds.Observed,
                "fixture blocking evidence",
                "The input case supplies contemporaneous blocking evidence; blocking investigation takes precedence."));
        }

        return evidence;
    }

    private static FindingEvidence BuildCatalogEvidence(
        long queryId,
        DiagnosticCase? diagnosticCase,
        IndexCoverageAnalysis? indexAnalysis)
    {
        if (diagnosticCase is null
            || (diagnosticCase.ClusteredKey is null
                && diagnosticCase.EqualityColumn is null
                && diagnosticCase.RangeColumn is null
                && diagnosticCase.Projection is null
                && diagnosticCase.Indexes is null))
        {
            return new FindingEvidence(
                "E2",
                EvidenceKinds.Unavailable,
                "fixture catalog",
                $"No catalog snapshot was supplied for query {queryId}.");
        }

        var parts = new List<string>();
        if (diagnosticCase.ClusteredKey is null)
        {
            parts.Add("clustered key is unknown");
        }
        else if (diagnosticCase.ClusteredKey.Count == 0)
        {
            parts.Add("no clustered key was supplied");
        }
        else
        {
            parts.Add($"clustered key [{string.Join(", ", diagnosticCase.ClusteredKey)}]");
        }

        if (diagnosticCase.EqualityColumn is int equality && diagnosticCase.RangeColumn is int range)
        {
            parts.Add($"equality column {equality} and range column {range}");
        }
        else
        {
            parts.Add("equality or range column role is missing");
        }

        if (diagnosticCase.Projection is null)
        {
            parts.Add("projection is unknown");
        }
        else
        {
            parts.Add($"projection [{string.Join(", ", diagnosticCase.Projection)}]");
        }

        if (diagnosticCase.Indexes is null)
        {
            parts.Add("index list is unknown");
        }
        else if (diagnosticCase.Indexes.Count == 0)
        {
            parts.Add("no existing indexes were supplied");
        }
        else if (indexAnalysis is not null)
        {
            parts.Add("existing indexes: " + string.Join(
                "; ",
                indexAnalysis.Indexes.Select(index =>
                    $"{DescribeIndex(index)} keys [{string.Join(", ", index.Keys)}], includes [{string.Join(", ", index.Includes)}], enabled={FormatFlag(index.Enabled)}, filtered={FormatFlag(index.Filtered)}, hypothetical={FormatFlag(index.Hypothetical)}")));
        }
        else
        {
            parts.Add($"{diagnosticCase.Indexes.Count} existing index definition(s) supplied with incomplete metadata");
        }

        return new FindingEvidence(
            "E2",
            EvidenceKinds.Observed,
            "fixture catalog",
            string.Join(". ", parts) + ".");
    }

    private static List<string> FindMissingMetadata(DiagnosticCase diagnosticCase)
    {
        var missing = new List<string>();
        AddIfNull(missing, diagnosticCase.Bound, "bound");
        AddIfNull(missing, diagnosticCase.CatalogComplete, "catalog_complete");
        AddIfNull(missing, diagnosticCase.SchemaCurrent, "schema_current");
        AddIfNull(missing, diagnosticCase.EligibleRowstore, "eligible_rowstore");
        AddIfNull(missing, diagnosticCase.ResidualYear, "residual_year");
        AddIfNull(missing, diagnosticCase.UtcDatetime2, "utc_datetime2");
        AddIfNull(missing, diagnosticCase.ValidatedYearDomain, "validated_year_domain");
        return missing;
    }

    private static void AddIfNull(List<string> missing, bool? value, string name)
    {
        if (value is null)
        {
            missing.Add(name);
        }
    }

    private static void AddMissingMetadataReasoning(
        List<ReasoningStep> reasoning,
        DiagnosticCase diagnosticCase,
        IReadOnlyList<string> missing)
    {
        var predicateMissing = missing
            .Where(name => name is "bound" or "residual_year" or "utc_datetime2" or "validated_year_domain")
            .ToArray();
        var catalogMissing = missing
            .Where(name => name is "catalog_complete" or "schema_current" or "eligible_rowstore")
            .ToArray();
        if (predicateMissing.Length > 0)
        {
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                $"QRY-01 cannot evaluate the predicate because metadata is missing: {string.Join(", ", predicateMissing)}.",
                ["E3"]));
        }

        if (catalogMissing.Length > 0)
        {
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.ExistingCoverage,
                $"IDX-02 cannot evaluate coverage because catalog metadata is missing: {string.Join(", ", catalogMissing)}.",
                ["E2"]));
        }
    }

    private static void CollectFalseFlagReasons(
        DiagnosticCase diagnosticCase,
        List<string> manualReasons)
    {
        if (diagnosticCase.Bound == false)
        {
            manualReasons.Add("The predicate is not bound.");
        }

        if (diagnosticCase.CatalogComplete == false)
        {
            manualReasons.Add("The catalog snapshot is incomplete.");
        }

        if (diagnosticCase.SchemaCurrent == false)
        {
            manualReasons.Add("The catalog schema is stale.");
        }

        if (diagnosticCase.EligibleRowstore == false)
        {
            manualReasons.Add("The access path is not an eligible ordinary rowstore.");
        }

        if (diagnosticCase.ResidualYear == false)
        {
            manualReasons.Add("The residual YEAR predicate is not confirmed.");
        }

        if (diagnosticCase.UtcDatetime2 == false)
        {
            manualReasons.Add("The date column is not confirmed as UTC datetime2.");
        }

        if (diagnosticCase.ValidatedYearDomain == false)
        {
            manualReasons.Add("The supported year domain 1..9998 is not validated.");
        }
    }

    private static void AddManualReasoning(
        List<ReasoningStep> reasoning,
        DiagnosticCase diagnosticCase,
        IReadOnlyList<string> manualReasons)
    {
        var predicateFlags =
            diagnosticCase.Bound == false
            || diagnosticCase.ResidualYear == false
            || diagnosticCase.UtcDatetime2 == false
            || diagnosticCase.ValidatedYearDomain == false;
        var catalogFlags =
            diagnosticCase.CatalogComplete == false
            || diagnosticCase.SchemaCurrent == false
            || diagnosticCase.EligibleRowstore == false
            || diagnosticCase.EqualityColumn == diagnosticCase.RangeColumn;

        if (predicateFlags)
        {
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.Predicate,
                $"QRY-01 requires manual review: {string.Join(" ", manualReasons)}",
                ["E3"]));
        }

        if (catalogFlags)
        {
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.ExistingCoverage,
                $"IDX-02 requires manual review: {string.Join(" ", manualReasons)}",
                ["E2"]));
        }

        if (!predicateFlags && !catalogFlags)
        {
            reasoning.Add(new ReasoningStep(
                DiagnosticRuleIds.ExistingCoverage,
                $"The supplied metadata requires manual review: {string.Join(" ", manualReasons)}",
                ["E2", "E3"]));
        }
    }

    private static IReadOnlyList<IndexCandidate> BuildIndexCandidates(
        int equalityColumn,
        int rangeColumn,
        IReadOnlyList<int> projection,
        IReadOnlyList<int> clusteredKey)
    {
        var keys = new[] { equalityColumn, rangeColumn };
        var keySet = keys.ToHashSet();
        var implicitSet = clusteredKey.ToHashSet();
        var neededIncludes = projection
            .Where(column => !keySet.Contains(column) && !implicitSet.Contains(column))
            .Distinct()
            .ToArray();

        var candidates = new List<IndexCandidate>
        {
            new(keys, [], Filtered: false, Unique: false, CanExecute: false),
        };

        if (neededIncludes.Length > 0)
        {
            candidates.Add(new IndexCandidate(
                keys,
                neededIncludes,
                Filtered: false,
                Unique: false,
                CanExecute: false));
        }

        return candidates.AsReadOnly();
    }

    private static string DetermineGrade(string action, int repeats, bool complete)
    {
        if (action is DiagnosticActions.TestRewriteSuppressCoveredIndex
            or DiagnosticActions.CompareRewriteAndIndexInLab)
        {
            return FindingGrades.Corroborated;
        }

        if (action == DiagnosticActions.InvestigateBlocking && repeats >= 2 && complete)
        {
            return FindingGrades.Corroborated;
        }

        return FindingGrades.Clue;
    }

    private static DiagnosticConfidence DetermineConfidence(string action) =>
        action switch
        {
            DiagnosticActions.TestRewriteSuppressCoveredIndex => DiagnosticConfidence.High,
            DiagnosticActions.CompareRewriteAndIndexInLab => DiagnosticConfidence.Medium,
            DiagnosticActions.InvestigateBlocking => DiagnosticConfidence.Medium,
            _ => DiagnosticConfidence.Low,
        };

    private static ContractText BuildContractText(string action)
    {
        return action switch
        {
            DiagnosticActions.TestRewriteSuppressCoveredIndex => new ContractText(
                "Test a typed half-open UTC date range on the existing index.",
                "Investigate parameter skew if the typed range still performs poorly.",
                "Changing calendar boundaries, handling of NULL years or the upper domain can change results.",
                [
                    "Compare multisets, metadata and declared ordering with duplicates and NULLs.",
                    "Verify boundaries and leap years across the supported input domain.",
                    "Compare plans, per-call reads, CPU and write guardrails on an isolated copy.",
                ]),
            DiagnosticActions.CompareRewriteAndIndexInLab => new ContractText(
                "Compare the typed half-open UTC date-range rewrite alone with additive index alternatives in an isolated lab; no DDL is applied automatically.",
                "Keep the rewrite-only option, a narrow key-only index and a minimal covering index as separate lab alternatives, including making no change.",
                "Changing calendar boundaries, handling of NULL years or the upper domain can change results; a new index adds write, storage and concurrency cost.",
                [
                    "Compare multisets, metadata and declared ordering with duplicates and NULLs.",
                    "Verify boundaries and leap years across the supported input domain.",
                    "Compare rewrite-only, narrow-index and covering-index alternatives on an isolated copy.",
                    "Measure plans, per-call reads, CPU and write guardrails under the same workload window.",
                ]),
            DiagnosticActions.InvestigateBlocking => new ContractText(
                "Trace the blocking chain and transaction owner before testing any rewrite or index change.",
                "After blocking is resolved, re-evaluate QRY-01 and IDX-02 with fresh evidence.",
                "Acting on a rewrite or index before resolving blocking may obscure the root cause or worsen contention.",
                [
                    "Capture a contemporaneous blocking chain with session IDs, transaction owner and duration.",
                    "Re-run the bounded date-range review after blocking is resolved.",
                ]),
            DiagnosticActions.CollectMoreEvidence => new ContractText(
                "Collect the missing predicate, catalog and access-cost evidence before proposing a rewrite or index.",
                "Keep no change as the default until the missing evidence is captured.",
                "Guessing date semantics, catalog coverage or access cost could produce a non-equivalent rewrite or a duplicate index.",
                [
                    "Capture bound predicate features, predicate column type and UTC date semantics.",
                    "Capture a fresh complete catalog snapshot with ordered keys, includes and implicit clustered key.",
                    "Confirm access cost from repeated regular intervals and actual operator counters.",
                ]),
            _ => new ContractText(
                "Resolve stale catalog or ambiguous date semantics manually before considering a rewrite or index change.",
                "Keep the existing query and index design until a DBA confirms the predicate semantics and catalog snapshot.",
                "Guessing calendar boundaries or treating an unverified index as equivalent could change results or duplicate coverage.",
                [
                    "Verify the catalog snapshot and schema version against the target table.",
                    "Confirm bound predicate semantics, UTC datetime2 type and year domain 1..9998.",
                    "Re-run the bounded review after the metadata or semantics are resolved.",
                ]),
        };
    }

    private static string DescribeIndex(ExistingIndexAnalysis index) =>
        $"{DescribeIndexLabel(index)} ({DescribeIndexName(index)})";

    private static string DescribeIndexLabel(ExistingIndexAnalysis index) =>
        index.Name is null ? $"index {index.Ordinal + 1}" : $"index '{index.Name}'";

    private static string DescribeIndexName(ExistingIndexAnalysis index) =>
        index.Unique == true
            ? index.PrimaryKey == true ? "unique primary key" : "unique"
            : "nonunique";

    private static string FormatFlag(bool? value) =>
        value switch
        {
            true => "true",
            false => "false",
            null => "unknown",
        };

    private static string FormatCount(double value, string noun)
    {
        var unit = value == 1 ? noun : noun + "s";
        if (value >= 1_000_000)
        {
            var millions = value / 1_000_000;
            return $"{millions.ToString("0.###", CultureInfo.InvariantCulture)} million {unit}";
        }

        return $"{value.ToString("N0", CultureInfo.InvariantCulture)} {unit}";
    }

    private static string FormatUtc(DateTimeOffset value)
    {
        var utc = value.UtcDateTime;
        var text = utc.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture);
        if (utc.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            text += utc.ToString(".fffffff", CultureInfo.InvariantCulture).TrimEnd('0');
        }

        return text + "Z";
    }

    private sealed record ContractText(
        string ProposedTest,
        string Alternative,
        string Risk,
        IReadOnlyList<string> Validation);
}
