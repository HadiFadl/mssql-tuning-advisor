using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Advisor.Api.Tests;

[Collection(DefaultDemoApiCollection.Name)]
public sealed class DemoWorkflowTests
{
    private readonly DefaultDemoApiFixture _fixture;

    public DemoWorkflowTests(DefaultDemoApiFixture fixture)
    {
        _fixture = fixture;
    }

    private DemoApiTestServer Server => _fixture.Server;

    [Fact]
    public async Task Analysis_summary_preserves_Q42_and_Q77_metrics_and_ranking()
    {
        var (status, document, _) = await Server.GetJsonAsync("/v1/analyses/demo");
        using (document)
        {
            Assert.Equal(HttpStatusCode.OK, status);
            var root = document.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal("demo", root.GetProperty("analysis_id").GetString());
            Assert.Equal("demo-1", root.GetProperty("db_epoch").GetString());
            Assert.Equal("2026-01-05T08:00:00Z", root.GetProperty("window").GetProperty("start_utc").GetString());
            Assert.Equal("2026-01-05T10:00:00Z", root.GetProperty("window").GetProperty("end_utc").GetString());
            Assert.True(root.GetProperty("window").GetProperty("complete").GetBoolean());

            var coverage = root.GetProperty("coverage");
            Assert.True(coverage.GetProperty("window_complete").GetBoolean());
            Assert.Equal("raw_microseconds", coverage.GetProperty("input_format").GetString());
            Assert.Equal(2, coverage.GetProperty("query_count").GetInt32());
            Assert.Equal(2, coverage.GetProperty("interval_count").GetInt32());
            Assert.Equal(1, coverage.GetProperty("diagnostic_case_count").GetInt32());
            Assert.True(coverage.GetProperty("wait_capture_available").GetBoolean());

            AssertMetrics(root.GetProperty("totals").GetProperty("regular"), 4200, 180000, 1200000, 12000000);

            var queries = root.GetProperty("queries");
            Assert.Equal(2, queries.GetArrayLength());

            var q77 = queries[0];
            Assert.Equal(1, q77.GetProperty("rank").GetInt32());
            Assert.Equal(77, q77.GetProperty("query_id").GetInt64());
            Assert.Equal(81.5, q77.GetProperty("exposure_points").GetDouble());
            Assert.Equal(320, q77.GetProperty("mean_duration_ms").GetDouble());
            AssertMetrics(q77.GetProperty("regular"), 3000, 144000, 960000, 10200000);
            Assert.Equal([770], ReadLongs(q77.GetProperty("plan_ids")));
            Assert.Equal([1, 2], ReadLongs(q77.GetProperty("regular_interval_ids")));
            Assert.False(q77.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal(JsonValueKind.Null, q77.GetProperty("wait_milliseconds").ValueKind);
            Assert.Equal("demo-1-q77-1", q77.GetProperty("finding_id").GetString());
            Assert.Equal("/v1/analyses/demo/queries/77", q77.GetProperty("detail_url").GetString());
            Assert.Equal("/v1/queries/77/history", q77.GetProperty("history_url").GetString());
            Assert.Equal("/v1/findings/demo-1-q77-1", q77.GetProperty("finding_url").GetString());

            var q42 = queries[1];
            Assert.Equal(2, q42.GetProperty("rank").GetInt32());
            Assert.Equal(42, q42.GetProperty("query_id").GetInt64());
            Assert.Equal(18.5, q42.GetProperty("exposure_points").GetDouble());
            Assert.Equal(200, q42.GetProperty("mean_duration_ms").GetDouble());
            AssertMetrics(q42.GetProperty("regular"), 1200, 36000, 240000, 1800000);
            Assert.Equal([420], ReadLongs(q42.GetProperty("plan_ids")));
            Assert.Equal([1, 2], ReadLongs(q42.GetProperty("regular_interval_ids")));
            Assert.True(q42.GetProperty("wait_capture_available").GetBoolean());
            var waits = q42.GetProperty("wait_milliseconds");
            Assert.Equal(3600, waits.GetProperty("Buffer IO").GetDouble());
            Assert.Equal(150, waits.GetProperty("Lock").GetDouble());
            Assert.Equal("demo-1-q42-1", q42.GetProperty("finding_id").GetString());

            Assert.Equal("/v1/analyses/demo/queries", root.GetProperty("links").GetProperty("queries").GetString());
            Assert.Equal("/v1/analyses/demo/findings", root.GetProperty("links").GetProperty("findings").GetString());
        }
    }

    [Fact]
    public async Task Ranked_queries_and_query_detail_preserve_execution_type_separation()
    {
        var (ranksStatus, ranksDocument, _) = await Server.GetJsonAsync("/v1/analyses/demo/queries");
        using (ranksDocument)
        {
            Assert.Equal(HttpStatusCode.OK, ranksStatus);
            var ranks = ranksDocument.RootElement.GetProperty("queries");
            Assert.Equal([77, 42], ranks.EnumerateArray().Select(row => row.GetProperty("query_id").GetInt64()).ToArray());
        }

        var (detailStatus, detailDocument, _) = await Server.GetJsonAsync("/v1/analyses/demo/queries/42");
        using (detailDocument)
        {
            Assert.Equal(HttpStatusCode.OK, detailStatus);
            var root = detailDocument.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal(42, root.GetProperty("query_id").GetInt64());
            Assert.Equal(2, root.GetProperty("rank").GetInt32());
            Assert.Equal(18.5, root.GetProperty("exposure_points").GetDouble());
            Assert.Equal(200, root.GetProperty("mean_duration_ms").GetDouble());
            AssertMetrics(root.GetProperty("regular"), 1200, 36000, 240000, 1800000);

            var executionTypes = root.GetProperty("execution_types");
            Assert.Equal([0, 3, 4], executionTypes.EnumerateArray()
                .Select(item => item.GetProperty("execution_type").GetInt32()).ToArray());
            AssertMetrics(executionTypes[0].GetProperty("metrics"), 1200, 36000, 240000, 1800000);
            AssertMetrics(executionTypes[1].GetProperty("metrics"), 5, 10, 3000, 500);
            AssertMetrics(executionTypes[2].GetProperty("metrics"), 1, 1.2, 3, 20);

            Assert.Equal(3600, root.GetProperty("wait_milliseconds").GetProperty("Buffer IO").GetDouble());
            Assert.Equal(150, root.GetProperty("wait_milliseconds").GetProperty("Lock").GetDouble());
            Assert.True(root.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal("/v1/queries/42/history", root.GetProperty("links").GetProperty("history").GetString());
            Assert.Equal("/v1/findings/demo-1-q42-1", root.GetProperty("links").GetProperty("finding").GetString());
        }
    }

    [Fact]
    public async Task Query_history_returns_both_intervals_costs_and_wait_categories()
    {
        var (status, document, _) = await Server.GetJsonAsync("/v1/queries/42/history");
        using (document)
        {
            Assert.Equal(HttpStatusCode.OK, status);
            var root = document.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal("demo-1", root.GetProperty("db_epoch").GetString());
            Assert.Equal(42, root.GetProperty("query_id").GetInt64());
            AssertMetrics(root.GetProperty("regular"), 1200, 36000, 240000, 1800000);
            Assert.Equal(3600, root.GetProperty("wait_milliseconds").GetProperty("Buffer IO").GetDouble());
            Assert.Equal(150, root.GetProperty("wait_milliseconds").GetProperty("Lock").GetDouble());

            var intervals = root.GetProperty("intervals");
            Assert.Equal(2, intervals.GetArrayLength());

            var first = intervals[0];
            Assert.Equal(1, first.GetProperty("interval_id").GetInt64());
            var firstExecutions = first.GetProperty("executions");
            Assert.Equal(1, firstExecutions.GetArrayLength());
            var firstRegular = firstExecutions[0];
            Assert.Equal(0, firstRegular.GetProperty("execution_type").GetInt32());
            AssertMetrics(firstRegular.GetProperty("metrics"), 600, 12000, 90000, 600000);
            Assert.True(firstRegular.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal(2000, firstRegular.GetProperty("wait_milliseconds").GetProperty("Buffer IO").GetDouble());
            Assert.Equal(150, firstRegular.GetProperty("wait_milliseconds").GetProperty("Lock").GetDouble());

            var second = intervals[1];
            Assert.Equal(2, second.GetProperty("interval_id").GetInt64());
            var secondExecutions = second.GetProperty("executions");
            Assert.Equal(3, secondExecutions.GetArrayLength());
            Assert.Equal([0, 3, 4], secondExecutions.EnumerateArray()
                .Select(item => item.GetProperty("execution_type").GetInt32()).ToArray());
            AssertMetrics(secondExecutions[0].GetProperty("metrics"), 600, 24000, 150000, 1200000);
            Assert.Equal(1600, secondExecutions[0].GetProperty("wait_milliseconds").GetProperty("Buffer IO").GetDouble());
            Assert.False(secondExecutions[0].GetProperty("wait_milliseconds").TryGetProperty("Lock", out _));
            AssertMetrics(secondExecutions[1].GetProperty("metrics"), 5, 10, 3000, 500);
            Assert.Equal(5000, secondExecutions[1].GetProperty("wait_milliseconds").GetProperty("Lock").GetDouble());
            AssertMetrics(secondExecutions[2].GetProperty("metrics"), 1, 1.2, 3, 20);
            Assert.Equal(JsonValueKind.Null, secondExecutions[2].GetProperty("wait_milliseconds").ValueKind);
            Assert.False(secondExecutions[2].GetProperty("wait_capture_available").GetBoolean());
        }

        var (q77Status, q77Document, _) = await Server.GetJsonAsync("/v1/queries/77/history");
        using (q77Document)
        {
            Assert.Equal(HttpStatusCode.OK, q77Status);
            var root = q77Document.RootElement;
            AssertMetrics(root.GetProperty("regular"), 3000, 144000, 960000, 10200000);
            Assert.False(root.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("wait_milliseconds").ValueKind);
            var intervals = root.GetProperty("intervals");
            Assert.Equal(2, intervals.GetArrayLength());
            foreach (var interval in intervals.EnumerateArray())
            {
                var execution = Assert.Single(interval.GetProperty("executions").EnumerateArray());
                Assert.Equal(0, execution.GetProperty("execution_type").GetInt32());
                AssertMetrics(execution.GetProperty("metrics"), 1500, 72000, 480000, 5100000);
                Assert.False(execution.GetProperty("wait_capture_available").GetBoolean());
                Assert.Equal(JsonValueKind.Null, execution.GetProperty("wait_milliseconds").ValueKind);
            }
        }
    }

    [Fact]
    public async Task Findings_list_is_sorted_by_exposure_with_links_and_coverage()
    {
        var (status, document, _) = await Server.GetJsonAsync("/v1/analyses/demo/findings");
        using (document)
        {
            Assert.Equal(HttpStatusCode.OK, status);
            var root = document.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal("demo-1", root.GetProperty("db_epoch").GetString());
            Assert.Equal("2026-01-05T08:00:00Z", root.GetProperty("window").GetProperty("start_utc").GetString());
            Assert.True(root.GetProperty("coverage").GetProperty("window_complete").GetBoolean());
            Assert.Equal("raw_microseconds", root.GetProperty("coverage").GetProperty("input_format").GetString());
            Assert.Equal(2, root.GetProperty("coverage").GetProperty("finding_count").GetInt32());
            Assert.Equal(1, root.GetProperty("coverage").GetProperty("diagnostic_case_count").GetInt32());

            var findings = root.GetProperty("findings");
            Assert.Equal(2, findings.GetArrayLength());
            var q77 = findings[0];
            Assert.Equal("demo-1-q77-1", q77.GetProperty("finding_id").GetString());
            Assert.Equal(77, q77.GetProperty("query_id").GetInt64());
            Assert.Equal(81.5, q77.GetProperty("exposure_points").GetDouble());
            Assert.Equal("clue", q77.GetProperty("grade").GetString());
            Assert.Equal("open", q77.GetProperty("review_status").GetString());
            Assert.Equal("collect_more_evidence", q77.GetProperty("action").GetString());
            Assert.False(q77.GetProperty("can_execute").GetBoolean());
            Assert.Equal("/v1/findings/demo-1-q77-1", q77.GetProperty("detail_url").GetString());
            Assert.Equal("/v1/findings/demo-1-q77-1/evidence", q77.GetProperty("evidence_url").GetString());
            Assert.Equal("/v1/findings/demo-1-q77-1/recommendation", q77.GetProperty("recommendation_url").GetString());

            var q42 = findings[1];
            Assert.Equal("demo-1-q42-1", q42.GetProperty("finding_id").GetString());
            Assert.Equal(42, q42.GetProperty("query_id").GetInt64());
            Assert.Equal(18.5, q42.GetProperty("exposure_points").GetDouble());
            Assert.Equal("corroborated", q42.GetProperty("grade").GetString());
            Assert.Equal("test_rewrite_suppress_covered_index", q42.GetProperty("action").GetString());
            Assert.False(q42.GetProperty("can_execute").GetBoolean());
        }
    }

    [Fact]
    public async Task Q42_workflow_preserves_finding_evidence_recommendation_and_validation()
    {
        var (findingStatus, findingDocument, _) = await Server.GetJsonAsync("/v1/findings/demo-1-q42-1");
        using (findingDocument)
        {
            Assert.Equal(HttpStatusCode.OK, findingStatus);
            var finding = findingDocument.RootElement;
            Assert.Equal(1, finding.GetProperty("schema_version").GetInt32());
            Assert.True(finding.GetProperty("synthetic").GetBoolean());
            Assert.Equal("demo-1-q42-1", finding.GetProperty("finding_id").GetString());
            Assert.Equal("demo-1", finding.GetProperty("db_epoch").GetString());
            Assert.Equal(42, finding.GetProperty("query_id").GetInt64());
            Assert.Equal([420], ReadLongs(finding.GetProperty("plan_ids")));
            Assert.Equal(18.5, finding.GetProperty("exposure_points").GetDouble());
            Assert.Equal("corroborated", finding.GetProperty("grade").GetString());
            Assert.Equal("open", finding.GetProperty("review_status").GetString());
            Assert.Equal(
                "Do not propose a second covering index. The required ordered prefix and payload are present.",
                finding.GetProperty("reason_to_abstain").GetString());
            Assert.Equal(
                "Test a typed half-open UTC date range on the existing index.",
                finding.GetProperty("proposed_test").GetString());
            Assert.Equal(
                "Investigate parameter skew if the typed range still performs poorly.",
                finding.GetProperty("alternative").GetString());
            Assert.Equal(3, finding.GetProperty("validation").GetArrayLength());
            Assert.Equal(JsonValueKind.Null, finding.GetProperty("outcome_id").ValueKind);
            Assert.False(finding.GetProperty("can_execute").GetBoolean());
            Assert.Equal(
                ["QRY-01", "IDX-02"],
                finding.GetProperty("rules").EnumerateArray().Select(rule => rule.GetProperty("id").GetString()!).ToArray());
            var evidence = finding.GetProperty("evidence");
            Assert.Equal(
                ["E1", "E2", "E3", "E4"],
                evidence.EnumerateArray().Select(item => item.GetProperty("id").GetString()!).ToArray());
            Assert.Equal(
                ["observed", "observed", "inferred", "unavailable"],
                evidence.EnumerateArray().Select(item => item.GetProperty("kind").GetString()!).ToArray());
            Assert.Contains("1,200 regular calls", evidence[0].GetProperty("statement").GetString());
            Assert.Contains("1.8 million logical page reads", evidence[0].GetProperty("statement").GetString());
        }

        var (evidenceStatus, evidenceDocument, _) = await Server.GetJsonAsync("/v1/findings/demo-1-q42-1/evidence");
        using (evidenceDocument)
        {
            Assert.Equal(HttpStatusCode.OK, evidenceStatus);
            var root = evidenceDocument.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal("demo-1-q42-1", root.GetProperty("finding_id").GetString());
            Assert.Equal(42, root.GetProperty("query_id").GetInt64());
            Assert.False(root.GetProperty("can_execute").GetBoolean());
            Assert.Equal(4, root.GetProperty("evidence").GetArrayLength());
            var reasoning = root.GetProperty("reasoning");
            Assert.Contains(reasoning.EnumerateArray(), step => step.GetProperty("rule_id").GetString() == "QRY-01");
            Assert.Contains(reasoning.EnumerateArray(), step => step.GetProperty("rule_id").GetString() == "IDX-02");
            Assert.All(reasoning.EnumerateArray(), step =>
            {
                Assert.False(string.IsNullOrWhiteSpace(step.GetProperty("statement").GetString()));
                Assert.NotEmpty(step.GetProperty("evidence_ids").EnumerateArray());
            });
            Assert.Contains(
                root.GetProperty("limitations").EnumerateArray().Select(item => item.GetString()),
                limitation => limitation!.Contains("Actual operator counters", StringComparison.Ordinal));
        }

        var (recommendationStatus, recommendationDocument, _) = await Server.GetJsonAsync(
            "/v1/findings/demo-1-q42-1/recommendation");
        using (recommendationDocument)
        {
            Assert.Equal(HttpStatusCode.OK, recommendationStatus);
            var root = recommendationDocument.RootElement;
            Assert.True(root.GetProperty("synthetic").GetBoolean());
            Assert.Equal("test_rewrite_suppress_covered_index", root.GetProperty("action").GetString());
            Assert.Equal("high", root.GetProperty("confidence").GetString());
            Assert.False(root.GetProperty("can_execute").GetBoolean());

            var proposed = Assert.Single(root.GetProperty("proposed_actions").EnumerateArray());
            Assert.Equal("test_rewrite", proposed.GetProperty("kind").GetString());
            Assert.True(proposed.GetProperty("requires_lab").GetBoolean());
            Assert.False(proposed.GetProperty("can_execute").GetBoolean());

            var withheld = Assert.Single(root.GetProperty("withheld_actions").EnumerateArray());
            Assert.Equal("add_covering_index", withheld.GetProperty("kind").GetString());
            Assert.Contains("covering index", withheld.GetProperty("reason").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(withheld.GetProperty("can_execute").GetBoolean());

            var rewrite = root.GetProperty("rewrite");
            Assert.Equal(3, rewrite.GetProperty("column_id").GetInt32());
            Assert.Equal("@startUtc", rewrite.GetProperty("start_parameter_name").GetString());
            Assert.Equal("@endUtc", rewrite.GetProperty("end_parameter_name").GetString());
            Assert.Equal("datetime2(0)", rewrite.GetProperty("parameter_sql_type").GetString());
            Assert.Equal("column 3 >= @startUtc AND column 3 < @endUtc", rewrite.GetProperty("predicate_text").GetString());
            Assert.False(rewrite.GetProperty("can_execute").GetBoolean());

            Assert.Empty(root.GetProperty("index_candidates").EnumerateArray());
            var indexAnalysis = root.GetProperty("index_analysis");
            Assert.True(indexAnalysis.GetProperty("has_covering_support").GetBoolean());
            Assert.Equal([2, 3], ReadInts(indexAnalysis.GetProperty("supporting_indexes")[0].GetProperty("keys")));
            Assert.Equal([4], ReadInts(indexAnalysis.GetProperty("supporting_indexes")[0].GetProperty("includes")));
            Assert.Equal([1], ReadInts(indexAnalysis.GetProperty("supporting_indexes")[0].GetProperty("implicit_clustered_key_columns")));
            Assert.Contains(1, ReadInts(indexAnalysis.GetProperty("supporting_indexes")[0].GetProperty("leaf_coverage")));
            Assert.Contains(4, ReadInts(indexAnalysis.GetProperty("supporting_indexes")[0].GetProperty("leaf_coverage")));

            var validation = root.GetProperty("validation");
            Assert.Equal(
                "Test a typed half-open UTC date range on the existing index.",
                validation.GetProperty("proposed_test").GetString());
            Assert.Equal(3, validation.GetProperty("steps").GetArrayLength());
            Assert.All(validation.GetProperty("steps").EnumerateArray(), step =>
                Assert.False(string.IsNullOrWhiteSpace(step.GetString())));
        }
    }

    [Fact]
    public async Task Q77_workflow_abstains_with_missing_evidence_and_preserves_exposure()
    {
        var (findingStatus, findingDocument, _) = await Server.GetJsonAsync("/v1/findings/demo-1-q77-1");
        using (findingDocument)
        {
            Assert.Equal(HttpStatusCode.OK, findingStatus);
            var finding = findingDocument.RootElement;
            Assert.Equal(77, finding.GetProperty("query_id").GetInt64());
            Assert.Equal([770], ReadLongs(finding.GetProperty("plan_ids")));
            Assert.Equal(81.5, finding.GetProperty("exposure_points").GetDouble());
            Assert.Equal("clue", finding.GetProperty("grade").GetString());
            Assert.False(finding.GetProperty("can_execute").GetBoolean());
            Assert.Contains("Insufficient evidence", finding.GetProperty("reason_to_abstain").GetString());
            Assert.Contains("no bound diagnostic features", finding.GetProperty("reason_to_abstain").GetString());
            var evidence = finding.GetProperty("evidence");
            var e2 = evidence.EnumerateArray().Single(item => item.GetProperty("id").GetString() == "E2");
            var e3 = evidence.EnumerateArray().Single(item => item.GetProperty("id").GetString() == "E3");
            Assert.Equal("unavailable", e2.GetProperty("kind").GetString());
            Assert.Equal("unavailable", e3.GetProperty("kind").GetString());
            Assert.Contains("query 77", e2.GetProperty("statement").GetString());
            Assert.Contains("query 77", e3.GetProperty("statement").GetString());
        }

        var (evidenceStatus, evidenceDocument, _) = await Server.GetJsonAsync("/v1/findings/demo-1-q77-1/evidence");
        using (evidenceDocument)
        {
            Assert.Equal(HttpStatusCode.OK, evidenceStatus);
            var root = evidenceDocument.RootElement;
            Assert.Equal(77, root.GetProperty("query_id").GetInt64());
            Assert.False(root.GetProperty("can_execute").GetBoolean());
            Assert.Contains(
                root.GetProperty("reasoning").EnumerateArray(),
                step => step.GetProperty("rule_id").GetString() == "QRY-01");
            Assert.Contains(
                root.GetProperty("reasoning").EnumerateArray(),
                step => step.GetProperty("rule_id").GetString() == "IDX-02");
            Assert.Contains(
                root.GetProperty("limitations").EnumerateArray().Select(item => item.GetString()),
                limitation => limitation!.Contains("No rewrite or index recommendation", StringComparison.Ordinal));
        }

        var (recommendationStatus, recommendationDocument, _) = await Server.GetJsonAsync(
            "/v1/findings/demo-1-q77-1/recommendation");
        using (recommendationDocument)
        {
            Assert.Equal(HttpStatusCode.OK, recommendationStatus);
            var root = recommendationDocument.RootElement;
            Assert.Equal("collect_more_evidence", root.GetProperty("action").GetString());
            Assert.Equal("low", root.GetProperty("confidence").GetString());
            Assert.False(root.GetProperty("can_execute").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("rewrite").ValueKind);
            Assert.Equal(JsonValueKind.Null, root.GetProperty("index_analysis").ValueKind);
            Assert.Empty(root.GetProperty("index_candidates").EnumerateArray());
            var proposed = Assert.Single(root.GetProperty("proposed_actions").EnumerateArray());
            Assert.Equal("collect_evidence", proposed.GetProperty("kind").GetString());
            Assert.False(proposed.GetProperty("requires_lab").GetBoolean());
            Assert.False(proposed.GetProperty("can_execute").GetBoolean());
            var withheld = Assert.Single(root.GetProperty("withheld_actions").EnumerateArray());
            Assert.Equal("rewrite_and_index_recommendation", withheld.GetProperty("kind").GetString());
            Assert.False(withheld.GetProperty("can_execute").GetBoolean());
            Assert.NotEmpty(root.GetProperty("validation").GetProperty("steps").EnumerateArray());
        }
    }

    [Fact]
    public async Task Both_supplied_workload_formats_produce_identical_review_results_through_api()
    {
        await using var raw = await DemoApiTestServer.StartAsync();
        await using var aggregated = await DemoApiTestServer.StartAsync(
            extraArgs: "--Advisor:Demo:Fixture=aggregated");

        var paths = new[]
        {
            "/v1/analyses/demo",
            "/v1/analyses/demo/queries",
            "/v1/analyses/demo/queries/42",
            "/v1/analyses/demo/queries/77",
            "/v1/queries/42/history",
            "/v1/queries/77/history",
            "/v1/analyses/demo/findings",
            "/v1/findings/demo-1-q42-1",
            "/v1/findings/demo-1-q77-1",
            "/v1/findings/demo-1-q42-1/evidence",
            "/v1/findings/demo-1-q42-1/recommendation",
            "/v1/findings/demo-1-q77-1/evidence",
            "/v1/findings/demo-1-q77-1/recommendation",
        };

        foreach (var path in paths)
        {
            var (rawStatus, rawDocument, _) = await raw.GetJsonAsync(path);
            var (aggregatedStatus, aggregatedDocument, _) = await aggregated.GetJsonAsync(path);
            using (rawDocument)
            using (aggregatedDocument)
            {
                Assert.Equal(HttpStatusCode.OK, rawStatus);
                Assert.Equal(HttpStatusCode.OK, aggregatedStatus);
                var rawNode = JsonNode.Parse(rawDocument.RootElement.GetRawText())!;
                var aggregatedNode = JsonNode.Parse(aggregatedDocument.RootElement.GetRawText())!;
                if (path == "/v1/analyses/demo")
                {
                    Assert.Equal("raw_microseconds", rawNode["coverage"]!["input_format"]!.GetValue<string>());
                    Assert.Equal("aggregated_milliseconds", aggregatedNode["coverage"]!["input_format"]!.GetValue<string>());
                    rawNode["coverage"]!["input_format"] = "format";
                    aggregatedNode["coverage"]!["input_format"] = "format";
                }
                else if (path == "/v1/analyses/demo/findings")
                {
                    Assert.Equal("raw_microseconds", rawNode["coverage"]!["input_format"]!.GetValue<string>());
                    Assert.Equal("aggregated_milliseconds", aggregatedNode["coverage"]!["input_format"]!.GetValue<string>());
                    rawNode["coverage"]!["input_format"] = "format";
                    aggregatedNode["coverage"]!["input_format"] = "format";
                }

                Assert.True(
                    JsonNode.DeepEquals(rawNode, aggregatedNode),
                    $"Raw and aggregated responses differ for {path}.");
            }
        }
    }

    [Fact]
    public async Task ID_change_in_injected_fixture_changes_finding_identity_links_and_evidence()
    {
        var mutated = ApiTestData.MutateRaw(node =>
        {
            foreach (var row in node["runtime"]!.AsArray())
            {
                if (row!["query_id"]!.GetValue<long>() == 77)
                {
                    row["query_id"] = 777;
                }

                if (row["plan_id"]!.GetValue<long>() == 770)
                {
                    row["plan_id"] = 7770;
                }
            }
        });
        var source = new StaticDemoFixtureSource(mutated);
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source));

        var (listStatus, listDocument, _) = await server.GetJsonAsync("/v1/analyses/demo/findings");
        using (listDocument)
        {
            Assert.Equal(HttpStatusCode.OK, listStatus);
            var q777 = listDocument.RootElement.GetProperty("findings")[0];
            Assert.Equal("demo-1-q777-1", q777.GetProperty("finding_id").GetString());
            Assert.Equal(777, q777.GetProperty("query_id").GetInt64());
            Assert.Equal(81.5, q777.GetProperty("exposure_points").GetDouble());
            Assert.Equal("/v1/findings/demo-1-q777-1", q777.GetProperty("detail_url").GetString());
        }

        var (findingStatus, findingDocument, _) = await server.GetJsonAsync("/v1/findings/demo-1-q777-1");
        using (findingDocument)
        {
            Assert.Equal(HttpStatusCode.OK, findingStatus);
            var finding = findingDocument.RootElement;
            Assert.Equal(777, finding.GetProperty("query_id").GetInt64());
            Assert.Equal([7770], ReadLongs(finding.GetProperty("plan_ids")));
            var e2 = finding.GetProperty("evidence").EnumerateArray()
                .Single(item => item.GetProperty("id").GetString() == "E2");
            Assert.Contains("query 777", e2.GetProperty("statement").GetString());
        }

        var (oldStatus, oldDocument, _) = await server.GetJsonAsync("/v1/findings/demo-1-q77-1");
        using (oldDocument)
        {
            Assert.Equal(HttpStatusCode.NotFound, oldStatus);
            Assert.Equal("finding_not_found", oldDocument.RootElement.GetProperty("error").GetProperty("code").GetString());
        }
    }

    [Fact]
    public async Task Missing_wait_capture_is_reported_unavailable_without_changing_costs()
    {
        var mutated = ApiTestData.MutateRaw(node => node["waits"] = new JsonArray());
        var source = new StaticDemoFixtureSource(mutated, ApiTestData.DiagnosticCaseQ42());
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source));

        var (summaryStatus, summaryDocument, _) = await server.GetJsonAsync("/v1/analyses/demo");
        using (summaryDocument)
        {
            Assert.Equal(HttpStatusCode.OK, summaryStatus);
            var q42 = summaryDocument.RootElement.GetProperty("queries")[1];
            AssertMetrics(q42.GetProperty("regular"), 1200, 36000, 240000, 1800000);
            Assert.False(q42.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal(JsonValueKind.Null, q42.GetProperty("wait_milliseconds").ValueKind);
        }

        var (historyStatus, historyDocument, _) = await server.GetJsonAsync("/v1/queries/42/history");
        using (historyDocument)
        {
            Assert.Equal(HttpStatusCode.OK, historyStatus);
            var root = historyDocument.RootElement;
            AssertMetrics(root.GetProperty("regular"), 1200, 36000, 240000, 1800000);
            Assert.False(root.GetProperty("wait_capture_available").GetBoolean());
            Assert.Equal(JsonValueKind.Null, root.GetProperty("wait_milliseconds").ValueKind);
            Assert.All(root.GetProperty("intervals").EnumerateArray(), interval =>
                Assert.All(interval.GetProperty("executions").EnumerateArray(), execution =>
                {
                    Assert.False(execution.GetProperty("wait_capture_available").GetBoolean());
                    Assert.Equal(JsonValueKind.Null, execution.GetProperty("wait_milliseconds").ValueKind);
                }));
        }

        var (recommendationStatus, recommendationDocument, _) = await server.GetJsonAsync(
            "/v1/findings/demo-1-q42-1/recommendation");
        using (recommendationDocument)
        {
            Assert.Equal(HttpStatusCode.OK, recommendationStatus);
            Assert.Equal(
                "test_rewrite_suppress_covered_index",
                recommendationDocument.RootElement.GetProperty("action").GetString());
        }
    }

    [Fact]
    public async Task Incomplete_window_suppresses_priority_and_abstains_through_api()
    {
        var mutated = ApiTestData.MutateRaw(node => node["window"]!["complete"] = false);
        var source = new StaticDemoFixtureSource(mutated, ApiTestData.DiagnosticCaseQ42());
        await using var server = await DemoApiTestServer.StartAsync(
            services => services.AddSingleton<IDemoFixtureSource>(source));

        var (summaryStatus, summaryDocument, _) = await server.GetJsonAsync("/v1/analyses/demo");
        using (summaryDocument)
        {
            Assert.Equal(HttpStatusCode.OK, summaryStatus);
            Assert.False(summaryDocument.RootElement.GetProperty("coverage").GetProperty("window_complete").GetBoolean());
            Assert.All(summaryDocument.RootElement.GetProperty("queries").EnumerateArray(), query =>
                Assert.Equal(JsonValueKind.Null, query.GetProperty("exposure_points").ValueKind));
        }

        var (findingStatus, findingDocument, _) = await server.GetJsonAsync("/v1/findings/demo-1-q42-1");
        using (findingDocument)
        {
            Assert.Equal(HttpStatusCode.OK, findingStatus);
            var finding = findingDocument.RootElement;
            Assert.Equal(JsonValueKind.Null, finding.GetProperty("exposure_points").ValueKind);
            Assert.Equal("clue", finding.GetProperty("grade").GetString());
            Assert.False(finding.GetProperty("can_execute").GetBoolean());
        }

        var (recommendationStatus, recommendationDocument, _) = await server.GetJsonAsync(
            "/v1/findings/demo-1-q42-1/recommendation");
        using (recommendationDocument)
        {
            Assert.Equal(HttpStatusCode.OK, recommendationStatus);
            var root = recommendationDocument.RootElement;
            Assert.Equal("collect_more_evidence", root.GetProperty("action").GetString());
            Assert.Contains("incomplete", root.GetProperty("reason_to_abstain").GetString(), StringComparison.OrdinalIgnoreCase);
            Assert.False(root.GetProperty("can_execute").GetBoolean());
        }
    }

    private static void AssertMetrics(
        JsonElement metrics,
        long calls,
        double cpuMs,
        double durationMs,
        double readPages)
    {
        Assert.Equal(calls, metrics.GetProperty("calls").GetInt64());
        Assert.Equal(cpuMs, metrics.GetProperty("cpu_ms").GetDouble(), 9);
        Assert.Equal(durationMs, metrics.GetProperty("duration_ms").GetDouble(), 9);
        Assert.Equal(readPages, metrics.GetProperty("read_pages").GetDouble(), 9);
    }

    private static long[] ReadLongs(JsonElement array) =>
        array.EnumerateArray().Select(item => item.GetInt64()).ToArray();

    private static int[] ReadInts(JsonElement array) =>
        array.EnumerateArray().Select(item => item.GetInt32()).ToArray();
}
