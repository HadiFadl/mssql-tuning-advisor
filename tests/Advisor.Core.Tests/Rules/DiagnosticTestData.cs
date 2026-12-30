using System.Globalization;
using System.Text.Json;
using Advisor.Core.Rules;
using Advisor.Core.Workload;
using Xunit;

namespace Advisor.Core.Tests.Rules;

internal static class DiagnosticTestData
{
    public static WorkloadAnalysis RawOrdersAnalysis() =>
        WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(TestFixtures.RawOrders()));

    public static WorkloadAnalysis AggregatedAnalysis() =>
        WorkloadAnalysis.Create(WorkloadAggregator.Aggregate(TestFixtures.AggregatedIntervalTotals()));

    public static DiagnosticCase Q42Case() =>
        DiagnosticCaseJsonReader.ReadCase(TestFixtures.ReadText("fixtures/diagnostic_case_q42.json"))
        ?? throw new InvalidOperationException("Fixture case was not read.");

    public static DiagnosticFinding AnalyzeQ42(DiagnosticCase? diagnosticCase = null) =>
        DiagnosticEngine.Analyze(RawOrdersAnalysis(), 42, diagnosticCase ?? Q42Case())
        ?? throw new InvalidOperationException("Q42 finding was not produced.");

    public static DatePredicateFeature SupportedPredicate() =>
        new()
        {
            Pattern = DatePredicatePattern.YearEquals,
            ColumnId = 3,
            ColumnName = "OrderTime",
            ColumnType = TemporalColumnType.DateTime2,
            DateTime2Scale = 0,
            Semantics = DateSemantics.Utc,
            IsBoundParameter = true,
            ParameterName = "@year",
            YearDomain = YearDomainSupport.ValidatedSupported,
        };

    public static ExistingIndexDefinition CoveringIndex() =>
        new()
        {
            Name = "IX_Orders_Customer_Time",
            Keys = [2, 3],
            Includes = [4],
            Enabled = true,
            Filtered = false,
            Hypothetical = false,
            Unique = false,
            PrimaryKey = false,
            IsClustered = false,
        };

    public static void AssertFindingContract(DiagnosticFinding finding)
    {
        var contract = finding.Finding;
        var schemaText = TestFixtures.ReadText("reference/contracts/finding.schema.json");
        using var schema = JsonDocument.Parse(schemaText);
        var schemaRoot = schema.RootElement;
        var required = schemaRoot.GetProperty("required")
            .EnumerateArray()
            .Select(item => item.GetString()!)
            .ToArray();
        var properties = schemaRoot.GetProperty("properties")
            .EnumerateObject()
            .Select(property => property.Name)
            .ToArray();

        var json = JsonSerializer.Serialize(contract);
        using var serialized = JsonDocument.Parse(json);
        var actualNames = serialized.RootElement
            .EnumerateObject()
            .Select(property => property.Name)
            .Order(StringComparer.Ordinal)
            .ToArray();
        Assert.Equal(properties.Order(StringComparer.Ordinal), actualNames);
        Assert.All(required, name => Assert.Contains(name, actualNames));

        Assert.Equal(1, contract.SchemaVersion);
        Assert.True(contract.Synthetic);
        Assert.False(string.IsNullOrWhiteSpace(contract.FindingId));
        Assert.False(string.IsNullOrWhiteSpace(contract.DbEpoch));
        Assert.True(DateTimeOffset.TryParse(
            contract.Window.StartUtc,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var start));
        Assert.True(DateTimeOffset.TryParse(
            contract.Window.EndUtc,
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
            out var end));
        Assert.True(end > start);
        Assert.EndsWith("Z", contract.Window.StartUtc, StringComparison.Ordinal);
        Assert.EndsWith("Z", contract.Window.EndUtc, StringComparison.Ordinal);

        Assert.NotEmpty(contract.Rules);
        Assert.Equal(
            contract.Rules.Select(rule => rule.Id).Distinct(StringComparer.Ordinal).Count(),
            contract.Rules.Count);
        Assert.All(contract.Rules, rule =>
        {
            Assert.False(string.IsNullOrWhiteSpace(rule.Id));
            Assert.False(string.IsNullOrWhiteSpace(rule.Version));
        });

        Assert.True(contract.QueryId > 0);
        Assert.NotEmpty(contract.PlanIds);
        Assert.Equal(contract.PlanIds.Distinct().Count(), contract.PlanIds.Count);
        Assert.All(contract.PlanIds, planId => Assert.True(planId > 0));

        Assert.NotEmpty(contract.Evidence);
        Assert.Equal(
            contract.Evidence.Select(item => item.Id).Distinct(StringComparer.Ordinal).Count(),
            contract.Evidence.Count);
        Assert.All(contract.Evidence, item =>
        {
            Assert.False(string.IsNullOrWhiteSpace(item.Id));
            Assert.Contains(item.Kind, new[] { "observed", "estimated", "inferred", "unavailable" });
            Assert.False(string.IsNullOrWhiteSpace(item.Source));
            Assert.False(string.IsNullOrWhiteSpace(item.Statement));
        });

        if (contract.ExposurePoints.HasValue)
        {
            Assert.InRange(contract.ExposurePoints.Value, 0, 100);
        }

        Assert.Contains(contract.Grade, new[] { "clue", "corroborated", "lab_verified" });
        Assert.Contains(
            contract.ReviewStatus,
            new[]
            {
                "open", "investigating", "lab_requested", "verified", "inconclusive",
                "rejected", "snoozed", "stale", "externally_deployed", "observed",
                "regressed", "rolled_back",
            });
        Assert.False(string.IsNullOrWhiteSpace(contract.ProposedTest));
        Assert.False(string.IsNullOrWhiteSpace(contract.ReasonToAbstain));
        Assert.False(string.IsNullOrWhiteSpace(contract.Alternative));
        Assert.False(string.IsNullOrWhiteSpace(contract.Risk));
        Assert.NotEmpty(contract.Validation);
        Assert.Equal(
            contract.Validation.Distinct(StringComparer.Ordinal).Count(),
            contract.Validation.Count);
        Assert.All(contract.Validation, step => Assert.False(string.IsNullOrWhiteSpace(step)));
        Assert.Null(contract.OutcomeId);
        Assert.False(contract.CanExecute);

        Assert.All(finding.ProposedActions, action => Assert.False(action.CanExecute));
        Assert.All(finding.WithheldActions, action =>
        {
            Assert.False(string.IsNullOrWhiteSpace(action.Kind));
            Assert.False(string.IsNullOrWhiteSpace(action.Description));
            Assert.False(string.IsNullOrWhiteSpace(action.Reason));
            Assert.NotEmpty(action.EvidenceIds);
        });
        Assert.All(finding.IndexCandidates, candidate => Assert.False(candidate.CanExecute));
        if (finding.Rewrite is not null)
        {
            Assert.False(finding.Rewrite.CanExecute);
        }

        Assert.All(finding.Reasoning, step =>
        {
            Assert.False(string.IsNullOrWhiteSpace(step.RuleId));
            Assert.False(string.IsNullOrWhiteSpace(step.Statement));
            Assert.NotEmpty(step.EvidenceIds);
            Assert.All(step.EvidenceIds, id => Assert.Contains(contract.Evidence, item => item.Id == id));
        });
    }
}
