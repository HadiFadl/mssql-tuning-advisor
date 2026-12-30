namespace Advisor.Core.Rules;

public enum DatePredicatePattern
{
    None,
    YearEquals,
    OtherFunction,
    ColumnConversion,
    Other,
}

public enum TemporalColumnType
{
    DateTime2,
    DateTime,
    Date,
    DateTimeOffset,
    Other,
}

public enum DateSemantics
{
    Utc,
    Local,
    Unknown,
}

public enum YearDomainSupport
{
    ValidatedSupported,
    Unvalidated,
    IncludesYear9999,
    Unknown,
}

/// <summary>
/// Bounded, pre-bound predicate features. This represents the compiled predicate shape
/// and does not parse T-SQL.
/// </summary>
public sealed record DatePredicateFeature
{
    public DatePredicatePattern Pattern { get; init; } = DatePredicatePattern.None;

    public int? ColumnId { get; init; }

    public string? ColumnName { get; init; }

    public TemporalColumnType ColumnType { get; init; } = TemporalColumnType.Other;

    public int? DateTime2Scale { get; init; }

    public DateSemantics Semantics { get; init; } = DateSemantics.Unknown;

    public bool IsBoundParameter { get; init; }

    public string? ParameterName { get; init; }

    public YearDomainSupport YearDomain { get; init; } = YearDomainSupport.Unknown;
}

/// <summary>
/// Typed half-open UTC range rewrite. The object is descriptive only; CanExecute is
/// always false and no SQL is executed by the advisor.
/// </summary>
public sealed record DateRangeRewrite
{
    public const int MinimumSupportedYear = 1;
    public const int MaximumSupportedYear = 9998;
    public const string DefaultStartParameter = "@startUtc";
    public const string DefaultEndParameter = "@endUtc";

    public int ColumnId { get; init; }

    public string? ColumnName { get; init; }

    public string StartParameterName { get; init; } = DefaultStartParameter;

    public string EndParameterName { get; init; } = DefaultEndParameter;

    public string ParameterSqlType { get; init; } = "datetime2";

    public DateTimeOffset? StartUtc { get; init; }

    public DateTimeOffset? EndUtc { get; init; }

    public int MinimumYear { get; init; } = MinimumSupportedYear;

    public int MaximumYear { get; init; } = MaximumSupportedYear;

    public string PredicateText { get; init; } = string.Empty;

    public string ApplicationBinding { get; init; } = string.Empty;

    public IReadOnlyList<string> Semantics { get; init; } = [];

    public bool CanExecute => false;
}

public sealed record DatePredicateDetection(
    bool IsSupported,
    DatePredicateFeature? Predicate,
    IReadOnlyList<string> Reasons,
    DateRangeRewrite? Rewrite);

/// <summary>
/// Deterministic detection of the single supported non-SARGable date predicate:
/// YEAR(utc_datetime2_column) = @year, bound, with a validated year domain 1..9998.
/// </summary>
public static class DatePredicateDetector
{
    public static DatePredicateDetection Detect(DatePredicateFeature? predicate)
    {
        if (predicate is null)
        {
            return new DatePredicateDetection(
                false,
                null,
                ["No bound predicate features were supplied."],
                null);
        }

        var reasons = new List<string>();
        if (predicate.Pattern != DatePredicatePattern.YearEquals)
        {
            reasons.Add(predicate.Pattern switch
            {
                DatePredicatePattern.None => "The predicate is not a YEAR(column) = @year residual.",
                DatePredicatePattern.OtherFunction => "The column-side function is not the supported YEAR expression.",
                DatePredicatePattern.ColumnConversion => "A column-side conversion is outside the bounded QRY-01 pattern.",
                _ => "The predicate shape is not the supported YEAR(column) = @year pattern.",
            });
        }

        if (predicate.ColumnId is null or <= 0)
        {
            reasons.Add("The predicate column id is missing or invalid.");
        }

        if (predicate.ColumnType != TemporalColumnType.DateTime2)
        {
            reasons.Add("The predicate column is not datetime2.");
        }

        if (predicate.DateTime2Scale is < 0 or > 7)
        {
            reasons.Add("The datetime2 scale is missing or outside 0..7.");
        }

        if (predicate.Semantics != DateSemantics.Utc)
        {
            reasons.Add(predicate.Semantics == DateSemantics.Local
                ? "The column uses local date semantics; a UTC half-open range is not equivalent."
                : "The column's UTC date semantics are unresolved.");
        }

        if (!predicate.IsBoundParameter)
        {
            reasons.Add("The year predicate is not a bound parameter.");
        }

        if (predicate.YearDomain != YearDomainSupport.ValidatedSupported)
        {
            reasons.Add(predicate.YearDomain switch
            {
                YearDomainSupport.IncludesYear9999 =>
                    "The validated year domain includes 9999; the next-year upper bound is undefined.",
                YearDomainSupport.Unvalidated =>
                    "The year domain has not been validated as 1 through 9998.",
                _ => "The year domain is unknown.",
            });
        }

        if (reasons.Count > 0)
        {
            return new DatePredicateDetection(false, predicate, reasons, null);
        }

        var rewrite = BuildRewrite(predicate, validatedYear: null);
        return new DatePredicateDetection(
            true,
            predicate,
            ["Bound YEAR(column) = @year residual on a UTC datetime2 column with a validated year domain."],
            rewrite);
    }

    /// <summary>
    /// Creates a parameterized typed range rewrite, or a concrete annual interval when a
    /// validated year in 1..9998 is supplied. Returns null when the pattern is unsupported
    /// or the year is outside the documented domain.
    /// </summary>
    public static DateRangeRewrite? TryCreateRewrite(DatePredicateFeature? predicate, int? validatedYear = null)
    {
        var detection = Detect(predicate);
        if (!detection.IsSupported)
        {
            return null;
        }

        return BuildRewrite(predicate!, validatedYear);
    }

    private static DateRangeRewrite? BuildRewrite(DatePredicateFeature? predicate, int? validatedYear)
    {
        if (predicate?.ColumnId is not int columnId)
        {
            return null;
        }

        DateTimeOffset? start = null;
        DateTimeOffset? end = null;
        if (validatedYear.HasValue)
        {
            var year = validatedYear.Value;
            if (year < DateRangeRewrite.MinimumSupportedYear || year > DateRangeRewrite.MaximumSupportedYear)
            {
                return null;
            }

            start = new DateTimeOffset(year, 1, 1, 0, 0, 0, TimeSpan.Zero);
            end = new DateTimeOffset(year + 1, 1, 1, 0, 0, 0, TimeSpan.Zero);
        }

        var columnLabel = string.IsNullOrWhiteSpace(predicate.ColumnName)
            ? $"column {columnId}"
            : predicate.ColumnName!;
        var sqlType = predicate.DateTime2Scale is int scale
            ? $"datetime2({scale})"
            : "datetime2";
        var startParameter = DateRangeRewrite.DefaultStartParameter;
        var endParameter = DateRangeRewrite.DefaultEndParameter;

        return new DateRangeRewrite
        {
            ColumnId = columnId,
            ColumnName = predicate.ColumnName,
            StartParameterName = startParameter,
            EndParameterName = endParameter,
            ParameterSqlType = sqlType,
            StartUtc = start,
            EndUtc = end,
            PredicateText = $"{columnLabel} >= {startParameter} AND {columnLabel} < {endParameter}",
            ApplicationBinding =
                $"Validate the requested year in {DateRangeRewrite.MinimumSupportedYear}..{DateRangeRewrite.MaximumSupportedYear}, " +
                "bind @startUtc to the first instant of that UTC year and @endUtc to the first instant of the next UTC year, " +
                "using the same datetime2 type as the column.",
            Semantics =
            [
                "Half-open UTC interval: the start instant is included and the next year's first instant is excluded.",
                "Both range parameters use the same typed datetime2 scale as the indexed column; no string conversion is used.",
                "Leap day and every instant within the requested year are included; the year 9999 domain is rejected.",
                "NULL timestamps match neither YEAR(column) = @year nor the half-open range.",
                "Result multiplicity and ordering ties are unchanged; ties remain unordered unless the statement declares an order.",
            ],
        };
    }
}
