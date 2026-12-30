using Advisor.Core.Rules;
using Xunit;

namespace Advisor.Core.Tests.Rules;

public sealed class DatePredicateDetectorTests
{
    [Fact]
    public void Supported_pattern_produces_parameterized_typed_rewrite()
    {
        var detection = DatePredicateDetector.Detect(DiagnosticTestData.SupportedPredicate());

        Assert.True(detection.IsSupported);
        Assert.NotNull(detection.Rewrite);
        var rewrite = detection.Rewrite;
        Assert.Equal(3, rewrite.ColumnId);
        Assert.Equal("OrderTime", rewrite.ColumnName);
        Assert.Equal("@startUtc", rewrite.StartParameterName);
        Assert.Equal("@endUtc", rewrite.EndParameterName);
        Assert.Equal("datetime2(0)", rewrite.ParameterSqlType);
        Assert.Null(rewrite.StartUtc);
        Assert.Null(rewrite.EndUtc);
        Assert.Equal(1, rewrite.MinimumYear);
        Assert.Equal(9998, rewrite.MaximumYear);
        Assert.Equal("OrderTime >= @startUtc AND OrderTime < @endUtc", rewrite.PredicateText);
        Assert.Contains("1..9998", rewrite.ApplicationBinding, StringComparison.Ordinal);
        Assert.Contains(rewrite.Semantics, item => item.Contains("Half-open UTC interval", StringComparison.Ordinal));
        Assert.Contains(rewrite.Semantics, item => item.Contains("Leap day", StringComparison.Ordinal));
        Assert.Contains(rewrite.Semantics, item => item.Contains("NULL timestamps", StringComparison.Ordinal));
        Assert.False(rewrite.CanExecute);
    }

    [Fact]
    public void Missing_column_name_uses_stable_column_label()
    {
        var predicate = DiagnosticTestData.SupportedPredicate() with { ColumnName = null };
        var rewrite = DatePredicateDetector.TryCreateRewrite(predicate);

        Assert.NotNull(rewrite);
        Assert.Equal("column 3 >= @startUtc AND column 3 < @endUtc", rewrite.PredicateText);
        Assert.Null(rewrite.ColumnName);
    }

    [Theory]
    [InlineData(1, "0001-01-01T00:00:00Z", "0002-01-01T00:00:00Z")]
    [InlineData(2023, "2023-01-01T00:00:00Z", "2024-01-01T00:00:00Z")]
    [InlineData(2024, "2024-01-01T00:00:00Z", "2025-01-01T00:00:00Z")]
    [InlineData(9998, "9998-01-01T00:00:00Z", "9999-01-01T00:00:00Z")]
    public void Validated_year_produces_utc_half_open_boundaries(int year, string expectedStart, string expectedEnd)
    {
        var rewrite = DatePredicateDetector.TryCreateRewrite(
            DiagnosticTestData.SupportedPredicate(),
            year);

        Assert.NotNull(rewrite);
        Assert.Equal(DateTimeOffset.Parse(expectedStart), rewrite.StartUtc);
        Assert.Equal(DateTimeOffset.Parse(expectedEnd), rewrite.EndUtc);
        Assert.Equal(TimeSpan.Zero, rewrite.StartUtc!.Value.Offset);
        Assert.Equal(TimeSpan.Zero, rewrite.EndUtc!.Value.Offset);
        Assert.True(rewrite.StartUtc < rewrite.EndUtc);
        Assert.False(rewrite.CanExecute);
    }

    [Fact]
    public void Leap_day_is_inside_and_next_year_start_is_excluded()
    {
        var rewrite = DatePredicateDetector.TryCreateRewrite(
            DiagnosticTestData.SupportedPredicate(),
            2024);

        Assert.NotNull(rewrite);
        var start = rewrite.StartUtc!.Value;
        var end = rewrite.EndUtc!.Value;
        Assert.Equal(TimeSpan.FromDays(366), end - start);
        var leapDay = new DateTimeOffset(2024, 2, 29, 23, 59, 59, TimeSpan.Zero);
        Assert.True(leapDay >= start && leapDay < end);
        var nextYearFirstInstant = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        Assert.False(nextYearFirstInstant >= start && nextYearFirstInstant < end);
        var lastInstant = new DateTimeOffset(2024, 12, 31, 23, 59, 59, TimeSpan.Zero);
        Assert.True(lastInstant >= start && lastInstant < end);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(9999)]
    [InlineData(10000)]
    public void Year_outside_supported_domain_abstains_from_rewrite(int year)
    {
        Assert.Null(DatePredicateDetector.TryCreateRewrite(
            DiagnosticTestData.SupportedPredicate(),
            year));
    }

    [Fact]
    public void Missing_datetime2_scale_is_rejected_instead_of_defaulting_to_datetime2()
    {
        var predicate = DiagnosticTestData.SupportedPredicate() with { DateTime2Scale = null };
        var detection = DatePredicateDetector.Detect(predicate);

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Rewrite);
        Assert.Contains(detection.Reasons, reason => reason.Contains("scale is missing", StringComparison.Ordinal));
        Assert.Null(DatePredicateDetector.TryCreateRewrite(predicate));
    }

    [Theory]
    [InlineData(DatePredicatePattern.None)]
    [InlineData(DatePredicatePattern.OtherFunction)]
    [InlineData(DatePredicatePattern.ColumnConversion)]
    [InlineData(DatePredicatePattern.Other)]
    public void Unsupported_predicate_patterns_are_not_detected(DatePredicatePattern pattern)
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { Pattern = pattern });

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Rewrite);
        Assert.NotEmpty(detection.Reasons);
        Assert.Null(DatePredicateDetector.TryCreateRewrite(
            DiagnosticTestData.SupportedPredicate() with { Pattern = pattern }));
    }

    [Theory]
    [InlineData(TemporalColumnType.DateTime)]
    [InlineData(TemporalColumnType.Date)]
    [InlineData(TemporalColumnType.DateTimeOffset)]
    [InlineData(TemporalColumnType.Other)]
    public void Non_datetime2_column_types_are_not_detected(TemporalColumnType columnType)
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { ColumnType = columnType });

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Rewrite);
        Assert.Contains(detection.Reasons, reason => reason.Contains("datetime2", StringComparison.Ordinal));
    }

    [Fact]
    public void Local_or_unknown_date_semantics_are_not_detected()
    {
        var local = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { Semantics = DateSemantics.Local });
        var unknown = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { Semantics = DateSemantics.Unknown });

        Assert.False(local.IsSupported);
        Assert.Contains(local.Reasons, reason => reason.Contains("local date semantics", StringComparison.Ordinal));
        Assert.False(unknown.IsSupported);
        Assert.Contains(unknown.Reasons, reason => reason.Contains("unresolved", StringComparison.Ordinal));
    }

    [Fact]
    public void Unbound_predicate_is_not_detected()
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { IsBoundParameter = false });

        Assert.False(detection.IsSupported);
        Assert.Contains(detection.Reasons, reason => reason.Contains("bound parameter", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(YearDomainSupport.Unvalidated)]
    [InlineData(YearDomainSupport.IncludesYear9999)]
    [InlineData(YearDomainSupport.Unknown)]
    public void Unvalidated_or_unsupported_year_domain_is_not_detected(YearDomainSupport domain)
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { YearDomain = domain });

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Rewrite);
        Assert.NotEmpty(detection.Reasons);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-5)]
    public void Missing_or_invalid_column_id_is_not_detected(int? columnId)
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { ColumnId = columnId });

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Rewrite);
        Assert.Contains(detection.Reasons, reason => reason.Contains("column id", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(8)]
    public void Invalid_datetime2_scale_is_not_detected(int scale)
    {
        var detection = DatePredicateDetector.Detect(
            DiagnosticTestData.SupportedPredicate() with { DateTime2Scale = scale });

        Assert.False(detection.IsSupported);
        Assert.Contains(detection.Reasons, reason => reason.Contains("scale", StringComparison.Ordinal));
    }

    [Fact]
    public void Missing_predicate_feature_abstains()
    {
        var detection = DatePredicateDetector.Detect(null);

        Assert.False(detection.IsSupported);
        Assert.Null(detection.Predicate);
        Assert.Null(detection.Rewrite);
        Assert.Contains(detection.Reasons, reason => reason.Contains("No bound predicate", StringComparison.Ordinal));
    }
}
