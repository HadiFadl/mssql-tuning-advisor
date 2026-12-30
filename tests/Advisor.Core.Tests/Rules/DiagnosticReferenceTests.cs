using System.Text.Json;
using System.Text.Json.Nodes;
using Advisor.Core.Rules;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests.Rules;

public sealed class DiagnosticReferenceTests
{
    [Fact]
    public void Q42_reference_decision_matches_expected_and_suppresses_duplicate_index()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var diagnosticCase = DiagnosticTestData.Q42Case();
        var finding = DiagnosticEngine.Analyze(analysis, 42, diagnosticCase);
        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);

        using var expected = TestFixtures.Expected();
        Assert.Equal(
            expected.RootElement.GetProperty("action").GetString(),
            finding.Action);
        Assert.Equal(DiagnosticActions.TestRewriteSuppressCoveredIndex, finding.Action);

        var contract = finding.Finding;
        Assert.Equal(42, contract.QueryId);
        Assert.Equal("demo-1", contract.DbEpoch);
        Assert.Equal([420], contract.PlanIds);
        Assert.Equal(18.5, contract.ExposurePoints);
        Assert.Equal("corroborated", contract.Grade);
        Assert.Equal("open", contract.ReviewStatus);
        Assert.Equal(
            ["QRY-01", "IDX-02"],
            contract.Rules.Select(rule => rule.Id).ToArray());
        Assert.All(contract.Rules, rule => Assert.Equal("0.1", rule.Version));
        Assert.Equal("2026-01-05T08:00:00Z", contract.Window.StartUtc);
        Assert.Equal("2026-01-05T10:00:00Z", contract.Window.EndUtc);
        Assert.True(contract.Window.Complete);
        Assert.Equal(
            "Do not propose a second covering index. The required ordered prefix and payload are present.",
            contract.ReasonToAbstain);
        Assert.Equal("Test a typed half-open UTC date range on the existing index.", contract.ProposedTest);
        Assert.Equal("Investigate parameter skew if the typed range still performs poorly.", contract.Alternative);
        Assert.Equal(3, contract.Validation.Count);
        Assert.Null(contract.OutcomeId);
        Assert.False(contract.CanExecute);

        Assert.Equal(DiagnosticConfidence.High, finding.Confidence);
        Assert.NotNull(finding.Rewrite);
        Assert.Equal("@startUtc", finding.Rewrite.StartParameterName);
        Assert.Equal("@endUtc", finding.Rewrite.EndParameterName);
        Assert.Equal("datetime2(0)", finding.Rewrite.ParameterSqlType);
        Assert.Null(finding.Rewrite.StartUtc);
        Assert.Null(finding.Rewrite.EndUtc);
        Assert.Equal("column 3 >= @startUtc AND column 3 < @endUtc", finding.Rewrite.PredicateText);
        Assert.False(finding.Rewrite.CanExecute);

        Assert.NotNull(finding.IndexAnalysis);
        Assert.True(finding.IndexAnalysis.HasCoveringSupport);
        var supporting = Assert.Single(finding.IndexAnalysis.SupportingIndexes);
        Assert.Equal([2, 3], supporting.Keys);
        Assert.Equal([4], supporting.Includes);
        Assert.Equal([1], supporting.ImplicitClusteredKeyColumns);
        Assert.Contains(1, supporting.LeafCoverage);
        Assert.Contains(4, supporting.LeafCoverage);

        Assert.Empty(finding.IndexCandidates);
        var proposed = Assert.Single(finding.ProposedActions);
        Assert.Equal("test_rewrite", proposed.Kind);
        Assert.True(proposed.RequiresLab);
        Assert.False(proposed.CanExecute);
        var withheld = Assert.Single(finding.WithheldActions);
        Assert.Equal("add_covering_index", withheld.Kind);
        Assert.Contains("covering index", withheld.Reason, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(["E1", "E2", "E3", "E4"], contract.Evidence.Select(item => item.Id).ToArray());
        var e1 = contract.Evidence.Single(item => item.Id == "E1");
        Assert.Equal("observed", e1.Kind);
        Assert.Contains("1,200 regular calls", e1.Statement, StringComparison.Ordinal);
        Assert.Contains("1.8 million logical page reads", e1.Statement, StringComparison.Ordinal);
        Assert.Contains("2 synthetic intervals", e1.Statement, StringComparison.Ordinal);
        Assert.Equal("observed", contract.Evidence.Single(item => item.Id == "E2").Kind);
        Assert.Equal("inferred", contract.Evidence.Single(item => item.Id == "E3").Kind);
        Assert.Equal("unavailable", contract.Evidence.Single(item => item.Id == "E4").Kind);

        Assert.Contains(finding.Reasoning, step => step.RuleId == "QRY-01");
        Assert.Contains(finding.Reasoning, step => step.RuleId == "IDX-02");
        Assert.Contains(finding.Limitations, item => item.Contains("Actual operator counters", StringComparison.Ordinal));
        Assert.Contains(finding.Limitations, item => item.Contains("does not parse arbitrary customer SQL", StringComparison.Ordinal));
    }

    [Fact]
    public void Raw_and_aggregated_inputs_produce_the_same_Q42_diagnostic_decision()
    {
        var raw = DiagnosticEngine.Analyze(
            DiagnosticTestData.RawOrdersAnalysis(),
            42,
            DiagnosticTestData.Q42Case());
        var aggregated = DiagnosticEngine.Analyze(
            DiagnosticTestData.AggregatedAnalysis(),
            42,
            DiagnosticTestData.Q42Case());

        Assert.NotNull(raw);
        Assert.NotNull(aggregated);
        DiagnosticTestData.AssertFindingContract(raw);
        DiagnosticTestData.AssertFindingContract(aggregated);
        Assert.Equal(raw.Action, aggregated.Action);
        Assert.Equal(raw.Finding.ExposurePoints, aggregated.Finding.ExposurePoints);
        Assert.Equal(raw.Finding.QueryId, aggregated.Finding.QueryId);
        Assert.Equal(raw.Finding.PlanIds, aggregated.Finding.PlanIds);
        Assert.Equal(
            JsonSerializer.Serialize(raw.Rewrite),
            JsonSerializer.Serialize(aggregated.Rewrite));
        Assert.Equal(raw.Finding.ProposedTest, aggregated.Finding.ProposedTest);
        Assert.Equal(raw.Finding.ReasonToAbstain, aggregated.Finding.ReasonToAbstain);
        Assert.Equal(raw.IndexCandidates, aggregated.IndexCandidates);
        Assert.Equal(raw.IndexAnalysis!.HasCoveringSupport, aggregated.IndexAnalysis!.HasCoveringSupport);
        Assert.Equal(
            raw.IndexAnalysis.SupportingIndexes.Select(index => (index.Keys, index.Includes, index.LeafCoverage)),
            aggregated.IndexAnalysis.SupportingIndexes.Select(index => (index.Keys, index.Includes, index.LeafCoverage)));
    }

    [Fact]
    public void Q77_without_bound_features_abstains_and_keeps_exposure()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var finding = DiagnosticEngine.Analyze(analysis, 77, diagnosticCase: null);

        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, finding.Action);
        Assert.Equal(DiagnosticConfidence.Low, finding.Confidence);
        Assert.Equal(77, finding.Finding.QueryId);
        Assert.Equal(81.5, finding.Finding.ExposurePoints);
        Assert.Equal([770], finding.Finding.PlanIds);
        Assert.Equal("clue", finding.Finding.Grade);
        Assert.Equal(["QRY-01", "IDX-02"], finding.Finding.Rules.Select(rule => rule.Id).ToArray());
        Assert.Null(finding.Rewrite);
        Assert.Null(finding.IndexAnalysis);
        Assert.Empty(finding.IndexCandidates);
        Assert.Contains("Insufficient evidence", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);
        Assert.Contains("no bound diagnostic features", finding.Finding.ReasonToAbstain, StringComparison.Ordinal);

        var e1 = finding.Finding.Evidence.Single(item => item.Id == "E1");
        Assert.Equal("observed", e1.Kind);
        Assert.Contains("3,000 regular calls", e1.Statement, StringComparison.Ordinal);
        Assert.Contains("10.2 million logical page reads", e1.Statement, StringComparison.Ordinal);
        Assert.Equal("unavailable", finding.Finding.Evidence.Single(item => item.Id == "E2").Kind);
        Assert.Equal("unavailable", finding.Finding.Evidence.Single(item => item.Id == "E3").Kind);
        Assert.Contains("query 77", finding.Finding.Evidence.Single(item => item.Id == "E2").Statement, StringComparison.Ordinal);
        Assert.Contains("query 77", finding.Finding.Evidence.Single(item => item.Id == "E3").Statement, StringComparison.Ordinal);

        Assert.Contains(finding.ProposedActions, action => action.Kind == "collect_evidence");
        Assert.Contains(finding.WithheldActions, action => action.Kind == "rewrite_and_index_recommendation");
        Assert.All(finding.ProposedActions, action => Assert.False(action.CanExecute));
        Assert.Contains(finding.Reasoning, step => step.RuleId == "QRY-01");
        Assert.Contains(finding.Reasoning, step => step.RuleId == "IDX-02");
    }

    [Fact]
    public void Analyze_all_orders_findings_by_exposure_and_abstains_for_Q77()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var cases = new Dictionary<long, DiagnosticCase>
        {
            [42] = DiagnosticTestData.Q42Case(),
        };

        var findings = DiagnosticEngine.AnalyzeAll(analysis, cases);

        Assert.Equal([77, 42], findings.Select(finding => finding.Finding.QueryId).ToArray());
        Assert.Equal(DiagnosticActions.CollectMoreEvidence, findings[0].Action);
        Assert.Equal(DiagnosticActions.TestRewriteSuppressCoveredIndex, findings[1].Action);
        Assert.All(findings, DiagnosticTestData.AssertFindingContract);
    }

    [Fact]
    public void Unrelated_query_id_with_same_facts_returns_same_decision_under_new_identity()
    {
        var node = TestFixtures.RawOrdersNode();
        foreach (var row in node["runtime"]!.AsArray())
        {
            if (row!["query_id"]!.GetValue<long>() == 42)
            {
                row["query_id"] = 99;
            }

            if (row["plan_id"]!.GetValue<long>() == 420)
            {
                row["plan_id"] = 999;
            }
        }

        foreach (var wait in node["waits"]!.AsArray())
        {
            if (wait!["plan_id"]!.GetValue<long>() == 420)
            {
                wait["plan_id"] = 999;
            }
        }

        node["case"]!["query_id"] = 99;
        node["case"]!["indexes"]![0]!["clustered"] = false;
        var json = TestFixtures.Serialize(node);
        var analysis = WorkloadAnalysis.Create(
            WorkloadAggregator.Aggregate(WorkloadJsonReader.ReadRaw(json)));
        var diagnosticCase = DiagnosticCaseJsonReader.ReadCase(json);
        Assert.NotNull(diagnosticCase);

        var original = DiagnosticTestData.AnalyzeQ42();
        var finding = DiagnosticEngine.Analyze(analysis, 99, diagnosticCase);
        Assert.NotNull(finding);
        DiagnosticTestData.AssertFindingContract(finding);

        Assert.Equal(original.Action, finding.Action);
        Assert.Equal(99, finding.Finding.QueryId);
        Assert.Equal([999], finding.Finding.PlanIds);
        Assert.Equal(original.Finding.ExposurePoints, finding.Finding.ExposurePoints);
        Assert.Equal(
            JsonSerializer.Serialize(original.Rewrite),
            JsonSerializer.Serialize(finding.Rewrite));
        Assert.Equal(original.Finding.ProposedTest, finding.Finding.ProposedTest);
        Assert.Equal(original.Finding.ReasonToAbstain, finding.Finding.ReasonToAbstain);
        Assert.NotEqual(original.Finding.FindingId, finding.Finding.FindingId);
        Assert.Null(DiagnosticEngine.Analyze(analysis, 42, diagnosticCase: null));
    }

    [Fact]
    public void Contract_serialization_has_exactly_the_schema_properties()
    {
        var finding = DiagnosticTestData.AnalyzeQ42();
        var json = JsonSerializer.Serialize(finding.Finding);
        using var parsed = JsonDocument.Parse(json);
        using var schema = JsonDocument.Parse(
            TestFixtures.ReadText("reference/contracts/finding.schema.json"));
        using var example = JsonDocument.Parse(
            TestFixtures.ReadText("reference/contracts/finding.example.json"));

        var schemaProperties = schema.RootElement.GetProperty("properties")
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var actualProperties = parsed.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var exampleProperties = example.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(schemaProperties, actualProperties);
        Assert.Equal(exampleProperties, actualProperties);
        Assert.Equal(JsonValueKind.False, parsed.RootElement.GetProperty("can_execute").ValueKind);
        Assert.Equal(1, parsed.RootElement.GetProperty("schema_version").GetInt32());
        Assert.Equal(JsonValueKind.Null, parsed.RootElement.GetProperty("outcome_id").ValueKind);
        Assert.False(parsed.RootElement.TryGetProperty("measured_savings", out _));
        Assert.DoesNotContain("measured_savings", json, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Finding_identity_and_content_are_deterministic()
    {
        var first = DiagnosticTestData.AnalyzeQ42();
        var second = DiagnosticTestData.AnalyzeQ42();

        Assert.Equal(first.Finding.FindingId, second.Finding.FindingId);
        Assert.Equal(first.Action, second.Action);
        Assert.Equal(
            JsonSerializer.Serialize(first.Finding),
            JsonSerializer.Serialize(second.Finding));
        Assert.Equal(
            JsonSerializer.Serialize(first.IndexCandidates),
            JsonSerializer.Serialize(second.IndexCandidates));
        Assert.Equal(
            JsonSerializer.Serialize(first.Rewrite),
            JsonSerializer.Serialize(second.Rewrite));
        Assert.Equal(
            first.Reasoning.Select(step => step.Statement),
            second.Reasoning.Select(step => step.Statement));
    }

    [Fact]
    public void T02_numerical_results_are_preserved_alongside_diagnostics()
    {
        var analysis = DiagnosticTestData.RawOrdersAnalysis();
        var q42 = analysis.FindQuery(42)!;
        var q77 = analysis.FindQuery(77)!;

        TestFixtures.AssertMetrics(
            new WorkloadMetrics(1200, 36000, 240000, 1800000),
            q42.Regular);
        Assert.Equal(200, q42.MeanDurationMs);
        Assert.Equal(18.5, q42.ExposurePoints);
        Assert.Equal(3600, q42.WaitMilliseconds!["Buffer IO"]);
        Assert.Equal(150, q42.WaitMilliseconds["Lock"]);
        Assert.Equal(81.5, q77.ExposurePoints);

        var finding = DiagnosticEngine.Analyze(analysis, 42, DiagnosticTestData.Q42Case());
        Assert.NotNull(finding);
        Assert.Equal(q42.ExposurePoints, finding.Finding.ExposurePoints);
        Assert.Equal(q42.PlanIds, finding.Finding.PlanIds);
    }
}
