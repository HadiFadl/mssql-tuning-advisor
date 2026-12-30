using Advisor.Core.Rules;
using Xunit;

namespace Advisor.Core.Tests.Rules;

public sealed class IndexCoverageAnalyzerTests
{
    private static IndexCoverageAnalysis Analyze(
        ExistingIndexDefinition index,
        int[]? clusteredKey = null,
        int[]? projection = null)
    {
        return IndexCoverageAnalyzer.Analyze(
            2,
            3,
            projection ?? [1, 3, 4],
            clusteredKey ?? [1],
            [index]);
    }

    [Fact]
    public void Covering_index_with_implicit_clustered_key_supports_rewrite()
    {
        var analysis = Analyze(DiagnosticTestData.CoveringIndex());

        Assert.True(analysis.HasCoveringSupport);
        var index = Assert.Single(analysis.Indexes);
        Assert.True(index.MetadataComplete);
        Assert.True(index.IsUsable);
        Assert.True(index.HasRequiredKeyOrder);
        Assert.True(index.SupportsRewrite);
        Assert.Equal([2, 3], index.Keys);
        Assert.Equal([4], index.Includes);
        Assert.Equal([1], index.ImplicitClusteredKeyColumns);
        Assert.Contains(1, index.LeafCoverage);
        Assert.Contains(2, index.LeafCoverage);
        Assert.Contains(3, index.LeafCoverage);
        Assert.Contains(4, index.LeafCoverage);
        Assert.Empty(index.MissingProjectionColumns);
        Assert.Empty(index.RejectionReasons);
        Assert.Single(analysis.SupportingIndexes);
        Assert.Single(analysis.UsablePrefixIndexes);
    }

    [Fact]
    public void Missing_clustered_locator_breaks_projection_coverage()
    {
        var analysis = Analyze(DiagnosticTestData.CoveringIndex(), clusteredKey: []);

        Assert.False(analysis.HasCoveringSupport);
        var index = Assert.Single(analysis.Indexes);
        Assert.True(index.HasRequiredKeyOrder);
        Assert.True(index.IsUsable);
        Assert.False(index.SupportsRewrite);
        Assert.Empty(index.ImplicitClusteredKeyColumns);
        Assert.Equal([1], index.MissingProjectionColumns);
        Assert.Contains(index.RejectionReasons, reason => reason.Contains("projection column(s) 1", StringComparison.Ordinal));
        Assert.Empty(analysis.SupportingIndexes);
        Assert.Single(analysis.UsablePrefixIndexes);
    }

    [Fact]
    public void Missing_include_breaks_projection_coverage()
    {
        var index = DiagnosticTestData.CoveringIndex() with { Includes = [] };
        var analysis = Analyze(index);

        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.Equal([4], analyzed.MissingProjectionColumns);
        Assert.False(analyzed.SupportsRewrite);
        Assert.Contains(analyzed.RejectionReasons, reason => reason.Contains("projection column(s) 4", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(new[] { 3, 2 }, "reversed")]
    [InlineData(new[] { 9, 2, 3 }, "Leading key is 9")]
    [InlineData(new[] { 2 }, "fewer than two key columns")]
    [InlineData(new int[0], "fewer than two key columns")]
    public void Wrong_key_order_or_insufficient_keys_does_not_support_rewrite(int[] keys, string expectedReason)
    {
        var index = DiagnosticTestData.CoveringIndex() with { Keys = keys };
        var analysis = Analyze(index);

        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.False(analyzed.HasRequiredKeyOrder);
        Assert.False(analyzed.SupportsRewrite);
        Assert.Contains(analyzed.RejectionReasons, reason => reason.Contains(expectedReason, StringComparison.Ordinal));
    }

    [Fact]
    public void Trailing_keys_after_range_do_not_break_required_prefix()
    {
        var index = DiagnosticTestData.CoveringIndex() with { Keys = [2, 3, 9] };
        var analysis = Analyze(index);

        Assert.True(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.True(analyzed.HasRequiredKeyOrder);
        Assert.True(analyzed.SupportsRewrite);
        Assert.Contains(9, analyzed.LeafCoverage);
    }

    [Fact]
    public void Include_order_is_immaterial_and_leaf_coverage_is_deduplicated()
    {
        var index = DiagnosticTestData.CoveringIndex() with
        {
            Includes = [4, 1, 4, 5],
        };
        var analysis = IndexCoverageAnalyzer.Analyze(2, 3, [1, 4], [1], [index]);

        Assert.True(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.Empty(analyzed.MissingProjectionColumns);
        Assert.Equal(analyzed.LeafCoverage.Distinct().Count(), analyzed.LeafCoverage.Count);
        Assert.Equal([4, 1, 5], analyzed.Includes);
    }

    [Theory]
    [InlineData("enabled")]
    [InlineData("filtered")]
    [InlineData("hypothetical")]
    public void Disabled_filtered_or_hypothetical_index_is_not_equivalent(string flag)
    {
        var index = DiagnosticTestData.CoveringIndex();
        index = flag switch
        {
            "enabled" => index with { Enabled = false },
            "filtered" => index with { Filtered = true },
            _ => index with { Hypothetical = true },
        };

        var analysis = Analyze(index);

        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.False(analyzed.IsUsable);
        Assert.False(analyzed.SupportsRewrite);
        Assert.Empty(analysis.UsablePrefixIndexes);
        var expectedReason = flag switch
        {
            "enabled" => "disabled",
            "filtered" => "filtered",
            _ => "hypothetical",
        };
        Assert.Contains(analyzed.RejectionReasons, reason => reason.Contains(expectedReason, StringComparison.OrdinalIgnoreCase));
    }

    [Theory]
    [InlineData("keys")]
    [InlineData("includes")]
    [InlineData("enabled")]
    [InlineData("filtered")]
    [InlineData("hypothetical")]
    [InlineData("clustered")]
    public void Missing_index_metadata_is_incomplete_and_never_equivalent(string missingField)
    {
        var index = DiagnosticTestData.CoveringIndex();
        index = missingField switch
        {
            "keys" => index with { Keys = null },
            "includes" => index with { Includes = null },
            "enabled" => index with { Enabled = null },
            "filtered" => index with { Filtered = null },
            "clustered" => index with { IsClustered = null },
            _ => index with { Hypothetical = null },
        };

        var analysis = Analyze(index);

        Assert.True(analysis.HasIncompleteIndexMetadata);
        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.False(analyzed.MetadataComplete);
        Assert.False(analyzed.SupportsRewrite);
        Assert.NotEmpty(analyzed.RejectionReasons);
    }

    [Fact]
    public void Unknown_clustered_status_is_not_treated_as_confirmed_nonclustered_index()
    {
        var index = DiagnosticTestData.CoveringIndex() with
        {
            Includes = [],
            IsClustered = null,
        };

        var analysis = IndexCoverageAnalyzer.Analyze(2, 3, [1, 2, 3], [1], [index]);

        Assert.True(analysis.HasIncompleteIndexMetadata);
        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.Null(analyzed.IsClustered);
        Assert.False(analyzed.MetadataComplete);
        Assert.Empty(analyzed.ImplicitClusteredKeyColumns);
        Assert.Equal([1], analyzed.MissingProjectionColumns);
        Assert.Contains(analyzed.RejectionReasons, reason =>
            reason.Contains("Clustered/nonclustered index status is missing", StringComparison.Ordinal));
    }

    [Fact]
    public void Null_index_definition_is_incomplete()
    {
        var analysis = IndexCoverageAnalyzer.Analyze(
            2,
            3,
            [1, 3, 4],
            [1],
            [null!]);

        Assert.True(analysis.HasIncompleteIndexMetadata);
        Assert.False(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.False(analyzed.MetadataComplete);
        Assert.Contains(analyzed.RejectionReasons, reason => reason.Contains("missing", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Any_usable_covering_index_among_multiple_suppresses_duplicate()
    {
        var disabledCovering = DiagnosticTestData.CoveringIndex() with
        {
            Name = "IX_Disabled",
            Enabled = false,
        };
        var enabledCovering = DiagnosticTestData.CoveringIndex() with
        {
            Name = "IX_Enabled",
        };
        var analysis = IndexCoverageAnalyzer.Analyze(
            2,
            3,
            [1, 3, 4],
            [1],
            [disabledCovering, enabledCovering]);

        Assert.True(analysis.HasCoveringSupport);
        var supporting = Assert.Single(analysis.SupportingIndexes);
        Assert.Equal("IX_Enabled", supporting.Name);
        Assert.Equal(2, analysis.Indexes.Count);
        Assert.Single(analysis.UsablePrefixIndexes);
    }

    [Fact]
    public void Unique_or_primary_key_index_can_support_and_keeps_distinct_metadata()
    {
        var index = DiagnosticTestData.CoveringIndex() with
        {
            Name = "PK_Orders",
            Unique = true,
            PrimaryKey = true,
        };
        var analysis = Analyze(index);

        Assert.True(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.True(analyzed.Unique);
        Assert.True(analyzed.PrimaryKey);
        Assert.True(analyzed.SupportsRewrite);
    }

    [Fact]
    public void Clustered_index_leaf_covers_projection_when_prefix_matches()
    {
        var index = new ExistingIndexDefinition
        {
            Name = "CX_Orders",
            Keys = [2, 3],
            Includes = [],
            Enabled = true,
            Filtered = false,
            Hypothetical = false,
            IsClustered = true,
        };
        var analysis = Analyze(index, clusteredKey: [], projection: [1, 4, 3]);

        Assert.True(analysis.HasCoveringSupport);
        var analyzed = Assert.Single(analysis.Indexes);
        Assert.True(analyzed.IsClustered);
        Assert.Empty(analyzed.ImplicitClusteredKeyColumns);
        Assert.Empty(analyzed.MissingProjectionColumns);
        Assert.True(analyzed.SupportsRewrite);
    }
}
