using System.Text.Json;
using Advisor.Core.Rules;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests.Rules;

public sealed class DiagnosticEngineTests
{
    private static DiagnosticCase WithIndex(DiagnosticCase diagnosticCase, ExistingIndexDefinition index)
    {
        return diagnosticCase with { Indexes = [index] };
    }

    [Fact]
    public void Missing_include_compares_rewrite_with_index_alternatives()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var mutated = WithIndex(
            diagnosticCase,
            diagnosticCase.Indexes![0] with { Includes = [] });

        var finding = DiagnosticTestData.AnalyzeQ42(mutated);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CompareRewriteAndIndexInLab, finding.Action);
        Assert.Equal("corroborated", finding.Finding.Grade);
        Assert.Equal(DiagnosticConfidence.Medium, finding.Confidence);
        Assert.NotNull(finding.Rewrite);
        Assert.Equal("@startUtc", finding.Rewrite.StartParameterName);
        Assert.NotNull(finding.IndexAnalysis);
        Assert.False(finding.IndexAnalysis.HasCoveringSupport);
        var analyzed = Assert.Single(finding.IndexAnalysis.Indexes);
        Assert.Equal([4], analyzed.MissingProjectionColumns);
        Assert.Contains("No enabled, unfiltered existing index", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.Contains("missing projection column(s) 4", string.Join(" ", finding.Reasoning.Select(step => step.Statement)), StringComparison.Ordinal);

        Assert.Equal(2, finding.IndexCandidates.Count);
        Assert.Equal([2, 3], finding.IndexCandidates[0].Keys);
        Assert.Empty(finding.IndexCandidates[0].Includes);
        Assert.Equal([2, 3], finding.IndexCandidates[1].Keys);
        Assert.Equal([4], finding.IndexCandidates[1].Includes);
        Assert.All(finding.IndexCandidates, candidate =>
        {
            Assert.False(candidate.Filtered);
            Assert.False(candidate.Unique);
            Assert.False(candidate.CanExecute);
        });

        Assert.Contains(finding.ProposedActions, action => action.Kind == "test_rewrite");
        Assert.Equal(2, finding.ProposedActions.Count(action => action.Kind == "compare_index_candidate"));
        Assert.Contains(finding.WithheldActions, action => action.Kind == "automatic_index_creation");
        Assert.DoesNotContain("CREATE INDEX", JsonSerializer.Serialize(finding), StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("DROP INDEX", JsonSerializer.Serialize(finding), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Reversed_key_prefix_compares_rewrite_with_index_alternatives()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var mutated = WithIndex(
            diagnosticCase,
            diagnosticCase.Indexes![0] with { Keys = [3, 2] });

        var finding = DiagnosticTestData.AnalyzeQ42(mutated);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CompareRewriteAndIndexInLab, finding.Action);
        Assert.NotNull(finding.IndexAnalysis);
        var analyzed = Assert.Single(finding.IndexAnalysis.Indexes);
        Assert.False(analyzed.HasRequiredKeyOrder);
        Assert.False(analyzed.SupportsRewrite);
        Assert.Contains(analyzed.RejectionReasons, reason => reason.Contains("reversed", StringComparison.OrdinalIgnoreCase));
        Assert.Equal([4], finding.IndexCandidates.Single(candidate => candidate.Includes.Count > 0).Includes);
        Assert.False(finding.Finding.CanExecute);
    }

    [Fact]
    public void Empty_clustered_key_changes_required_includes_in_candidates()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case() with { ClusteredKey = [] };
        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CompareRewriteAndIndexInLab, finding.Action);
        Assert.False(finding.IndexAnalysis!.HasCoveringSupport);
        Assert.Equal([1], finding.IndexAnalysis.Indexes[0].MissingProjectionColumns);
        var covering = finding.IndexCandidates.Single(candidate => candidate.Includes.Count > 0);
        Assert.Equal([1, 4], covering.Includes);
    }

    [Theory]
    [InlineData("filtered")]
    [InlineData("enabled")]
    [InlineData("hypothetical")]
    public void Disabled_filtered_or_hypothetical_index_is_not_counted_as_equivalent(string flag)
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var index = diagnosticCase.Indexes![0];
        index = flag switch
        {
            "filtered" => index with { Filtered = true },
            "enabled" => index with { Enabled = false },
            _ => index with { Hypothetical = true },
        };

        var finding = DiagnosticTestData.AnalyzeQ42(WithIndex(diagnosticCase, index));

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CompareRewriteAndIndexInLab, finding.Action);
        Assert.False(finding.IndexAnalysis!.HasCoveringSupport);
        Assert.Empty(finding.IndexAnalysis.SupportingIndexes);
        Assert.Contains(finding.IndexAnalysis.Indexes[0].RejectionReasons, reason =>
            reason.Contains(flag == "enabled" ? "disabled" : flag, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("catalog_complete")]
    [InlineData("schema_current")]
    [InlineData("eligible_rowstore")]
    [InlineData("bound")]
    [InlineData("residual_year")]
    [InlineData("utc_datetime2")]
    [InlineData("validated_year_domain")]
    public void Explicitly_false_semantics_or_stale_catalog_requires_manual_review(string flag)
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        diagnosticCase = flag switch
        {
            "catalog_complete" => diagnosticCase with { CatalogComplete = false },
            "schema_current" => diagnosticCase with { SchemaCurrent = false },
            "eligible_rowstore" => diagnosticCase with { EligibleRowstore = false },
            "bound" => diagnosticCase with { Bound = false },
            "residual_year" => diagnosticCase with { ResidualYear = false },
            "utc_datetime2" => diagnosticCase with { UtcDatetime2 = false },
            _ => diagnosticCase with { ValidatedYearDomain = false },
        };

        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.ManualReview, finding.Action);
        Assert.Equal(DiagnosticConfidence.Low, finding.Confidence);
        Assert.Equal("clue", finding.Finding.Grade);
        Assert.Null(finding.Rewrite);
        Assert.Empty(finding.IndexCandidates);
        Assert.Contains("Manual review required", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.Contains(finding.WithheldActions, action => action.Kind == "rewrite_and_index_recommendation");
        Assert.False(finding.Finding.CanExecute);
    }

    [Fact]
    public void Ambiguous_equality_and_range_columns_require_manual_review()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case() with { RangeColumn = 2 };

        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.ManualReview, finding.Action);
        Assert.Null(finding.Rewrite);
        Assert.Contains("distinct", finding.Finding.ReasonToAbstain, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("catalog_complete")]
    [InlineData("schema_current")]
    [InlineData("eligible_rowstore")]
    [InlineData("bound")]
    [InlineData("access_cost_confirmed")]
    [InlineData("residual_year")]
    [InlineData("utc_datetime2")]
    [InlineData("validated_year_domain")]
    [InlineData("clustered_key")]
    [InlineData("equality_column")]
    [InlineData("range_column")]
    [InlineData("projection")]
    [InlineData("indexes")]
    public void Missing_metadata_abstains_and_requests_evidence(string missingField)
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        diagnosticCase = missingField switch
        {
            "catalog_complete" => diagnosticCase with { CatalogComplete = null },
            "schema_current" => diagnosticCase with { SchemaCurrent = null },
            "eligible_rowstore" => diagnosticCase with { EligibleRowstore = null },
            "bound" => diagnosticCase with { Bound = null },
            "access_cost_confirmed" => diagnosticCase with { AccessCostConfirmed = null },
            "residual_year" => diagnosticCase with { ResidualYear = null },
            "utc_datetime2" => diagnosticCase with { UtcDatetime2 = null },
            "validated_year_domain" => diagnosticCase with { ValidatedYearDomain = null },
            "clustered_key" => diagnosticCase with { ClusteredKey = null },
            "equality_column" => diagnosticCase with { EqualityColumn = null },
            "range_column" => diagnosticCase with { RangeColumn = null },
            "projection" => diagnosticCase with { Projection = null },
            _ => diagnosticCase with { Indexes = null },
        };

        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Equal(DiagnosticConfidence.Low, finding.Confidence);
        Assert.Null(finding.Rewrite);
        Assert.Empty(finding.IndexCandidates);
        Assert.Contains("Insufficient evidence", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.Contains(finding.WithheldActions, action => action.Kind == "rewrite_and_index_recommendation");
        Assert.False(finding.Finding.CanExecute);
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("includes")]
    [InlineData("enabled")]
    [InlineData("filtered")]
    [InlineData("hypothetical")]
    [InlineData("clustered")]
    public void Incomplete_index_definition_abstains(string missingField)
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var index = diagnosticCase.Indexes![0];
        index = missingField switch
        {
            "keys" => index with { Keys = null },
            "includes" => index with { Includes = null },
            "enabled" => index with { Enabled = null },
            "filtered" => index with { Filtered = null },
            "clustered" => index with { IsClustered = null },
            _ => index with { Hypothetical = null },
        };

        var finding = DiagnosticTestData.AnalyzeQ42(WithIndex(diagnosticCase, index));

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Null(finding.Rewrite);
        Assert.Contains("Index metadata is incomplete", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        if (missingField == "clustered")
        {
            Assert.Contains(
                "Clustered/nonclustered index status is missing",
                finding.Finding.ReasonToAbstain,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void Reference_fixture_missing_clustered_status_abstains_instead_of_suppressing_duplicate_index()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var referenceCase = DiagnosticCaseJsonReader.ReadCase(
            TestFixtures.ReadText("reference/fixtures/orders.json"));
        Assert.NotNull(referenceCase);
        var index = Assert.Single(referenceCase.Indexes!);
        Assert.Null(index.IsClustered);

        var finding = DiagnosticEngine.Analyze(analysis, 42, referenceCase);

        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Null(finding.Rewrite);
        Assert.False(finding.IndexAnalysis!.HasCoveringSupport);
        Assert.Contains(
            "Clustered/nonclustered index status is missing",
            finding.Finding.ReasonToAbstain,
            StringComparison.Ordinal);
    }

    [Fact]
    public void Access_cost_not_confirmed_collects_more_evidence()
    {
        var finding = DiagnosticTestData.AnalyzeQ42(
            DiagnosticTestData.Q42Case() with { AccessCostConfirmed = false });

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Null(finding.Rewrite);
        Assert.Contains("access cost is not confirmed", finding.Finding.ReasonToAbstain, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Incomplete_window_collects_more_evidence_and_suppresses_score()
    {
        var raw = TestFixtures.RawOrders();
        var incomplete = raw with
        {
            Window = raw.Window with { Complete = false },
        };
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(incomplete));

        var finding = DiagnosticEngine.Analyze(analysis, 42, DiagnosticTestData.Q42Case());

        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Null(finding.Finding.ExposurePoints);
        Assert.Null(finding.Rewrite);
        Assert.Contains("window is incomplete", finding.Finding.ReasonToAbstain, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Fewer_than_two_regular_intervals_collects_more_evidence()
    {
        var raw = TestFixtures.RawOrders();
        var singleInterval = raw with
        {
            Runtime = raw.Runtime.Where(row => row.IntervalId == 1 && row.QueryId == 42).ToArray(),
            Waits = raw.Waits.Where(row => row.IntervalId == 1 && row.PlanId == 420).ToArray(),
        };
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(singleInterval));

        var finding = DiagnosticEngine.Analyze(analysis, 42, DiagnosticTestData.Q42Case());

        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Null(finding.Rewrite);
        Assert.Contains("only 1 regular interval", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
    }

    [Fact]
    public void Blocking_override_takes_precedence_over_all_other_flags()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case() with
        {
            BlockingEvidence = true,
            CatalogComplete = false,
            SchemaCurrent = false,
            Bound = false,
            ResidualYear = false,
        };

        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.InvestigateBlocking, finding.Action);
        Assert.Equal(DiagnosticConfidence.Medium, finding.Confidence);
        Assert.Equal("corroborated", finding.Finding.Grade);
        Assert.Equal(["LOCK-01"], finding.Finding.Rules.Select(rule => rule.Id).ToArray());
        Assert.Null(finding.Rewrite);
        Assert.Empty(finding.IndexCandidates);
        Assert.Contains(finding.Finding.Evidence, item => item.Id == "E5" && item.Kind == "observed");
        Assert.Contains(finding.ProposedActions, action => action.Kind == "investigate_blocking");
        Assert.Contains(finding.WithheldActions, action => action.Kind == "rewrite_and_index_recommendation");
        Assert.Contains("Blocking evidence takes precedence", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.False(finding.Finding.CanExecute);
    }

    [Fact]
    public void Blocking_override_applies_even_to_incomplete_window()
    {
        var raw = TestFixtures.RawOrders();
        var analysis = WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(raw with
        {
            Window = raw.Window with { Complete = false },
        }));
        var diagnosticCase = DiagnosticTestData.Q42Case() with { BlockingEvidence = true };

        var finding = DiagnosticEngine.Analyze(analysis, 42, diagnosticCase);

        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.InvestigateBlocking, finding.Action);
        Assert.Equal("clue", finding.Finding.Grade);
        Assert.Null(finding.Finding.ExposurePoints);
    }

    [Fact]
    public void Case_bound_to_another_query_is_rejected()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var wrongCase = DiagnosticTestData.Q42Case() with { QueryId = 77 };

        var exception = Assert.Throws<DiagnosticValidationException>(
            () => DiagnosticEngine.Analyze(analysis, 42, wrongCase));
        Assert.Contains("77", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Unknown_query_returns_null()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        Assert.Null(DiagnosticEngine.Analyze(analysis, 12345, diagnosticCase: null));
    }

    [Fact]
    public void All_action_findings_map_to_valid_contracts_without_execution_authority()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var baseCase = DiagnosticTestData.Q42Case();
        var findings = new List<DiagnosticFinding>
        {
            DiagnosticEngine.Analyze(analysis, 42, baseCase)!,
            DiagnosticEngine.Analyze(
                analysis,
                42,
                WithIndex(baseCase, baseCase.Indexes![0] with { Includes = [] }))!,
            DiagnosticEngine.Analyze(analysis, 42, baseCase with { BlockingEvidence = true })!,
            DiagnosticEngine.Analyze(analysis, 42, baseCase with { SchemaCurrent = false })!,
            DiagnosticEngine.Analyze(analysis, 77, diagnosticCase: null)!,
        };

        Assert.Equal(
            [
                DiagnosticActions.TestRewriteSuppressCoveredIndex,
                DiagnosticActions.CompareRewriteAndIndexInLab,
                DiagnosticActions.InvestigateBlocking,
                DiagnosticActions.ManualReview,
                DiagnosticActions.CollectMoreEvidence,
            ],
            findings.Select(finding => finding.Action).ToArray());

        foreach (var finding in findings)
        {
            DiagnosticTestData.AssertFindingContract(finding);
            Assert.False(finding.Finding.CanExecute);
            Assert.Null(finding.Finding.OutcomeId);
            Assert.All(finding.ProposedActions, action => Assert.False(action.CanExecute));
            Assert.All(finding.WithheldActions, action => Assert.False(string.IsNullOrWhiteSpace(action.Reason)));
            Assert.All(finding.IndexCandidates, candidate => Assert.False(candidate.CanExecute));
            if (finding.Rewrite is not null)
            {
                Assert.False(finding.Rewrite.CanExecute);
            }
        }
    }

    [Fact]
    public void Findings_never_claim_measured_performance_improvement()
    {
        var finding = DiagnosticTestData.AnalyzeQ42();
        var serialized = JsonSerializer.Serialize(finding.Finding);

        Assert.DoesNotContain("measured_savings", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("predicted", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("improvement", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("speedup", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(finding.Limitations, item => item.Contains("No measured performance improvement is claimed", StringComparison.Ordinal));
    }

    [Fact]
    public void Multiple_indexes_with_one_covering_index_still_suppress_duplicate()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var disabled = diagnosticCase.Indexes![0] with { Name = "IX_Disabled", Enabled = false };
        var covering = diagnosticCase.Indexes[0] with { Name = "IX_Covering" };
        var mutated = diagnosticCase with { Indexes = [disabled, covering] };

        var finding = DiagnosticTestData.AnalyzeQ42(mutated);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.TestRewriteSuppressCoveredIndex, finding.Action);
        Assert.Single(finding.IndexAnalysis!.SupportingIndexes);
        Assert.Equal("IX_Covering", finding.IndexAnalysis.SupportingIndexes[0].Name);
        Assert.Empty(finding.IndexCandidates);
    }

    [Fact]
    public void No_existing_index_compares_rewrite_and_index_candidates()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case() with { Indexes = [] };

        var finding = DiagnosticTestData.AnalyzeQ42(diagnosticCase);

        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CompareRewriteAndIndexInLab, finding.Action);
        Assert.False(finding.IndexAnalysis!.HasCoveringSupport);
        Assert.Empty(finding.IndexAnalysis.Indexes);
        Assert.Contains("No existing index was supplied", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.Equal(2, finding.IndexCandidates.Count);
    }
}
