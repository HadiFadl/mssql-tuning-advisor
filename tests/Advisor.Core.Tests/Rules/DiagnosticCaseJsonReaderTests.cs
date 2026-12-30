using Advisor.Core.Rules;
using Xunit;

namespace Advisor.Core.Tests.Rules;

public sealed class DiagnosticCaseJsonReaderTests
{
    [Fact]
    public void Reads_supplied_fixture_case()
    {
        var diagnosticCase = DiagnosticTestData.Q42Case();

        Assert.Equal(42, diagnosticCase.QueryId);
        Assert.Equal(11, diagnosticCase.ObjectId);
        Assert.True(diagnosticCase.CatalogComplete);
        Assert.True(diagnosticCase.SchemaCurrent);
        Assert.True(diagnosticCase.EligibleRowstore);
        Assert.True(diagnosticCase.Bound);
        Assert.True(diagnosticCase.AccessCostConfirmed);
        Assert.True(diagnosticCase.ResidualYear);
        Assert.True(diagnosticCase.UtcDatetime2);
        Assert.True(diagnosticCase.ValidatedYearDomain);
        Assert.False(diagnosticCase.BlockingEvidence);
        Assert.Equal([1], diagnosticCase.ClusteredKey);
        Assert.Equal(2, diagnosticCase.EqualityColumn);
        Assert.Equal(3, diagnosticCase.RangeColumn);
        Assert.Equal([1, 3, 4], diagnosticCase.Projection);

        var index = Assert.Single(diagnosticCase.Indexes!);
        Assert.Equal([2, 3], index.Keys);
        Assert.Equal([4], index.Includes);
        Assert.True(index.Enabled);
        Assert.False(index.Filtered);
        Assert.False(index.Hypothetical);
        Assert.False(index.IsClustered);
        Assert.NotNull(diagnosticCase.Evidence);
        Assert.Equal(3, diagnosticCase.Evidence!.Count);
        Assert.True(diagnosticCase.Evidence.ContainsKey("E1"));
    }

    [Fact]
    public void Reference_fixture_without_clustered_field_keeps_clustered_status_unknown()
    {
        var diagnosticCase = DiagnosticCaseJsonReader.ReadCase(
            TestFixtures.ReadText("reference/fixtures/orders.json"));

        Assert.NotNull(diagnosticCase);
        var index = Assert.Single(diagnosticCase.Indexes!);
        Assert.Null(index.IsClustered);
    }

    [Fact]
    public void Missing_case_returns_empty_cases_and_null_single_case()
    {
        const string json = """
            {
              "synthetic": true,
              "runtime": [],
              "waits": []
            }
            """;

        Assert.Empty(DiagnosticCaseJsonReader.ReadCases(json));
        Assert.Null(DiagnosticCaseJsonReader.ReadCase(json));
    }

    [Fact]
    public void Reads_cases_array_and_rejects_duplicates()
    {
        const string json = """
            {
              "synthetic": true,
              "cases": [
                { "query_id": 42, "catalog_complete": true },
                { "query_id": 77, "catalog_complete": false }
              ]
            }
            """;
        var cases = DiagnosticCaseJsonReader.ReadCases(json);

        Assert.Equal([42, 77], cases.Keys.Order().ToArray());
        Assert.True(cases[42].CatalogComplete);
        Assert.False(cases[77].CatalogComplete);
        Assert.Throws<DiagnosticValidationException>(() => DiagnosticCaseJsonReader.ReadCase(json));

        const string duplicate = """
            {
              "synthetic": true,
              "cases": [
                { "query_id": 42 },
                { "query_id": 42 }
              ]
            }
            """;
        Assert.Throws<DiagnosticValidationException>(() => DiagnosticCaseJsonReader.ReadCases(duplicate));
    }

    [Fact]
    public void Missing_optional_metadata_is_null_not_false()
    {
        const string json = """
            {
              "synthetic": true,
              "case": { "query_id": 42 }
            }
            """;
        var diagnosticCase = DiagnosticCaseJsonReader.ReadCase(json);

        Assert.NotNull(diagnosticCase);
        Assert.Equal(42, diagnosticCase.QueryId);
        Assert.Null(diagnosticCase.CatalogComplete);
        Assert.Null(diagnosticCase.SchemaCurrent);
        Assert.Null(diagnosticCase.EligibleRowstore);
        Assert.Null(diagnosticCase.Bound);
        Assert.Null(diagnosticCase.AccessCostConfirmed);
        Assert.Null(diagnosticCase.ResidualYear);
        Assert.Null(diagnosticCase.UtcDatetime2);
        Assert.Null(diagnosticCase.ValidatedYearDomain);
        Assert.Null(diagnosticCase.BlockingEvidence);
        Assert.Null(diagnosticCase.ClusteredKey);
        Assert.Null(diagnosticCase.EqualityColumn);
        Assert.Null(diagnosticCase.RangeColumn);
        Assert.Null(diagnosticCase.Projection);
        Assert.Null(diagnosticCase.Indexes);
        Assert.Null(diagnosticCase.Evidence);
    }

    [Fact]
    public void Partial_index_definition_keeps_missing_fields_null()
    {
        const string json = """
            {
              "synthetic": true,
              "case": {
                "query_id": 42,
                "indexes": [
                  { "name": "IX_Partial", "keys": [2, 3] }
                ]
              }
            }
            """;
        var diagnosticCase = DiagnosticCaseJsonReader.ReadCase(json);

        Assert.NotNull(diagnosticCase);
        var index = Assert.Single(diagnosticCase.Indexes!);
        Assert.Equal("IX_Partial", index.Name);
        Assert.Equal([2, 3], index.Keys);
        Assert.Null(index.Includes);
        Assert.Null(index.Enabled);
        Assert.Null(index.Filtered);
        Assert.Null(index.Hypothetical);
    }

    [Theory]
    [InlineData("{")]
    [InlineData("[]")]
    [InlineData("""{ "synthetic": false, "case": { "query_id": 42 } }""")]
    [InlineData("""{ "case": { "query_id": 42 } }""")]
    [InlineData("""{ "synthetic": true, "case": { } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 0 } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": -1 } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "bound": "yes" } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "indexes": [ { "clustered": "no" } ] } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "clustered_key": [1, -2] } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "projection": "1,2" } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "indexes": {} } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "indexes": [ { "keys": [2, 3], "includes": [4], "enabled": true, "filtered": false, "hypothetical": false, "name": "" } ] } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "evidence": { "E1": 5 } } }""")]
    [InlineData("""{ "synthetic": true, "case": { "query_id": 42, "evidence": { "E1": "" } } }""")]
    [InlineData("""{ "synthetic": true, "cases": {} }""")]
    public void Rejects_non_synthetic_or_malformed_cases(string json)
    {
        Assert.Throws<DiagnosticValidationException>(() => DiagnosticCaseJsonReader.ReadCases(json));
    }
}
