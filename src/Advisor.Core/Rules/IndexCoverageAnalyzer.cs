namespace Advisor.Core.Rules;

/// <summary>Deterministic IDX-02 analysis for one supplied index definition.</summary>
public sealed record ExistingIndexAnalysis
{
    public int Ordinal { get; init; }

    public string? Name { get; init; }

    public IReadOnlyList<int> Keys { get; init; } = [];

    public IReadOnlyList<int> Includes { get; init; } = [];

    public bool? Enabled { get; init; }

    public bool? Filtered { get; init; }

    public bool? Hypothetical { get; init; }

    public bool? Unique { get; init; }

    public bool? PrimaryKey { get; init; }

    public bool? IsClustered { get; init; }

    public bool MetadataComplete { get; init; }

    public IReadOnlyList<int> ImplicitClusteredKeyColumns { get; init; } = [];

    public IReadOnlyList<int> LeafCoverage { get; init; } = [];

    public IReadOnlyList<int> MissingProjectionColumns { get; init; } = [];

    public bool HasRequiredKeyOrder { get; init; }

    public bool IsUsable { get; init; }

    public bool SupportsRewrite { get; init; }

    public IReadOnlyList<string> RejectionReasons { get; init; } = [];
}

public sealed class IndexCoverageAnalysis
{
    internal IndexCoverageAnalysis(
        int equalityColumn,
        int rangeColumn,
        IReadOnlyList<int> projection,
        IReadOnlyList<int> clusteredKey,
        IReadOnlyList<ExistingIndexAnalysis> indexes)
    {
        EqualityColumn = equalityColumn;
        RangeColumn = rangeColumn;
        Projection = projection;
        ClusteredKey = clusteredKey;
        Indexes = indexes;
        SupportingIndexes = indexes.Where(index => index.SupportsRewrite).ToArray();
        UsablePrefixIndexes = indexes
            .Where(index => index.MetadataComplete && index.IsUsable && index.HasRequiredKeyOrder)
            .ToArray();
    }

    public int EqualityColumn { get; }

    public int RangeColumn { get; }

    public IReadOnlyList<int> Projection { get; }

    public IReadOnlyList<int> ClusteredKey { get; }

    public IReadOnlyList<ExistingIndexAnalysis> Indexes { get; }

    public IReadOnlyList<ExistingIndexAnalysis> SupportingIndexes { get; }

    public IReadOnlyList<ExistingIndexAnalysis> UsablePrefixIndexes { get; }

    public bool HasIncompleteIndexMetadata => Indexes.Any(index => !index.MetadataComplete);

    public bool HasCoveringSupport => SupportingIndexes.Count > 0;
}

public static class IndexCoverageAnalyzer
{
    public static IndexCoverageAnalysis Analyze(
        int equalityColumn,
        int rangeColumn,
        IReadOnlyList<int> projection,
        IReadOnlyList<int> clusteredKey,
        IReadOnlyList<ExistingIndexDefinition> indexes)
    {
        ArgumentNullException.ThrowIfNull(projection);
        ArgumentNullException.ThrowIfNull(clusteredKey);
        ArgumentNullException.ThrowIfNull(indexes);

        var analyses = new List<ExistingIndexAnalysis>(indexes.Count);
        for (var ordinal = 0; ordinal < indexes.Count; ordinal++)
        {
            analyses.Add(AnalyzeIndex(
                ordinal,
                indexes[ordinal],
                equalityColumn,
                rangeColumn,
                projection,
                clusteredKey));
        }

        return new IndexCoverageAnalysis(
            equalityColumn,
            rangeColumn,
            projection.Distinct().ToArray(),
            clusteredKey.Distinct().ToArray(),
            analyses.AsReadOnly());
    }

    private static ExistingIndexAnalysis AnalyzeIndex(
        int ordinal,
        ExistingIndexDefinition? index,
        int equalityColumn,
        int rangeColumn,
        IReadOnlyList<int> projection,
        IReadOnlyList<int> clusteredKey)
    {
        var reasons = new List<string>();
        if (index is null)
        {
            return new ExistingIndexAnalysis
            {
                Ordinal = ordinal,
                MetadataComplete = false,
                RejectionReasons = ["Index definition is missing."],
            };
        }

        var keys = index.Keys;
        var includes = index.Includes;
        var metadataComplete =
            keys is not null
            && includes is not null
            && index.Enabled.HasValue
            && index.Filtered.HasValue
            && index.Hypothetical.HasValue
            && index.IsClustered.HasValue;

        if (keys is null)
        {
            reasons.Add("Key columns are missing.");
        }

        if (includes is null)
        {
            reasons.Add("Included columns are missing.");
        }

        if (!index.Enabled.HasValue)
        {
            reasons.Add("Enabled status is missing.");
        }

        if (!index.Filtered.HasValue)
        {
            reasons.Add("Filtered status is missing.");
        }

        if (!index.Hypothetical.HasValue)
        {
            reasons.Add("Hypothetical status is missing.");
        }

        if (!index.IsClustered.HasValue)
        {
            reasons.Add("Clustered/nonclustered index status is missing.");
        }

        var isClustered = index.IsClustered == true;
        IReadOnlyList<int> implicitClustered = index.IsClustered == false
            ? clusteredKey.Distinct().ToArray()
            : Array.Empty<int>();
        var keyList = keys?.ToArray() ?? [];
        var includeList = includes?.Distinct().ToArray() ?? [];

        IReadOnlyList<int> leafCoverage;
        if (isClustered)
        {
            // A clustered index leaf contains every table column; projection coverage is complete.
            leafCoverage = projection.Concat(keyList).Concat(includeList).Distinct().ToArray();
        }
        else
        {
            leafCoverage = keyList
                .Concat(includeList)
                .Concat(implicitClustered)
                .Distinct()
                .ToArray();
        }

        var coverageSet = leafCoverage.ToHashSet();
        var missingProjection = projection
            .Where(column => !coverageSet.Contains(column))
            .Distinct()
            .ToArray();

        var hasRequiredKeyOrder =
            keys is not null
            && keyList.Length >= 2
            && keyList[0] == equalityColumn
            && keyList[1] == rangeColumn;

        if (keys is not null && !hasRequiredKeyOrder)
        {
            if (keyList.Length < 2)
            {
                reasons.Add(
                    $"Index has fewer than two key columns; required ordered prefix is ({equalityColumn}, {rangeColumn}).");
            }
            else if (keyList[0] != equalityColumn)
            {
                reasons.Add(
                    keyList[0] == rangeColumn && keyList[1] == equalityColumn
                        ? $"Leading keys are reversed: found ({keyList[0]}, {keyList[1]}), required ({equalityColumn}, {rangeColumn})."
                        : $"Leading key is {keyList[0]}, not equality column {equalityColumn}.");
            }
            else
            {
                reasons.Add(
                    $"Second key is {keyList[1]}, not range column {rangeColumn}; the equality/range order is reversed or different.");
            }
        }

        if (missingProjection.Length > 0)
        {
            reasons.Add(
                $"Leaf coverage is missing projection column(s) {string.Join(", ", missingProjection)}.");
        }

        var isUsable =
            index.Enabled == true
            && index.Filtered == false
            && index.Hypothetical == false;

        if (index.Enabled == false)
        {
            reasons.Add("Index is disabled.");
        }

        if (index.Filtered == true)
        {
            reasons.Add("Index is filtered; filter implication is not established.");
        }

        if (index.Hypothetical == true)
        {
            reasons.Add("Index is hypothetical and not a physical equivalent.");
        }

        var supportsRewrite =
            metadataComplete
            && isUsable
            && hasRequiredKeyOrder
            && missingProjection.Length == 0;

        return new ExistingIndexAnalysis
        {
            Ordinal = ordinal,
            Name = index.Name,
            Keys = keyList,
            Includes = includeList,
            Enabled = index.Enabled,
            Filtered = index.Filtered,
            Hypothetical = index.Hypothetical,
            Unique = index.Unique,
            PrimaryKey = index.PrimaryKey,
            IsClustered = index.IsClustered,
            MetadataComplete = metadataComplete,
            ImplicitClusteredKeyColumns = implicitClustered,
            LeafCoverage = leafCoverage,
            MissingProjectionColumns = missingProjection,
            HasRequiredKeyOrder = hasRequiredKeyOrder,
            IsUsable = isUsable,
            SupportsRewrite = supportsRewrite,
            RejectionReasons = reasons.AsReadOnly(),
        };
    }
}
