using System.Globalization;
using System.Text.Json;

namespace Advisor.Core.Workload;

public static class WorkloadJsonReader
{
    public static IWorkloadBatch Read(Stream stream)
    {
        using var document = Parse(stream);
        return ReadRoot(document.RootElement);
    }

    public static IWorkloadBatch Read(string json)
    {
        using var document = Parse(json);
        return ReadRoot(document.RootElement);
    }

    public static RawWorkloadBatch ReadRaw(Stream stream)
    {
        using var document = Parse(stream);
        return ReadRawRoot(RequireObject(document.RootElement, "$"));
    }

    public static RawWorkloadBatch ReadRaw(string json)
    {
        using var document = Parse(json);
        return ReadRawRoot(RequireObject(document.RootElement, "$"));
    }

    public static AggregatedWorkloadBatch ReadAggregated(Stream stream)
    {
        using var document = Parse(stream);
        return ReadAggregatedRoot(RequireObject(document.RootElement, "$"));
    }

    public static AggregatedWorkloadBatch ReadAggregated(string json)
    {
        using var document = Parse(json);
        return ReadAggregatedRoot(RequireObject(document.RootElement, "$"));
    }

    public static WorkloadRollup ReadAndAggregate(Stream stream) =>
        WorkloadAggregator.Aggregate(Read(stream));

    public static WorkloadRollup ReadAndAggregate(string json) =>
        WorkloadAggregator.Aggregate(Read(json));

    private static IWorkloadBatch ReadRoot(JsonElement rootElement)
    {
        var root = RequireObject(rootElement, "$");
        WorkloadInputFormat format;
        if (root.TryGetProperty("input_kind", out var inputKind))
        {
            var kind = RequireNonEmptyString(inputKind, "$.input_kind");
            format = kind switch
            {
                "raw_microseconds" => WorkloadInputFormat.RawMicroseconds,
                "aggregated_milliseconds" => WorkloadInputFormat.AggregatedMilliseconds,
                _ => throw new WorkloadValidationException($"Unsupported input_kind '{kind}'."),
            };
        }
        else
        {
            format = WorkloadInputFormat.RawMicroseconds;
        }

        return format switch
        {
            WorkloadInputFormat.RawMicroseconds => ReadRawRoot(root),
            WorkloadInputFormat.AggregatedMilliseconds => ReadAggregatedRoot(root),
            _ => throw new WorkloadValidationException("Unsupported workload input format."),
        };
    }

    private static RawWorkloadBatch ReadRawRoot(JsonElement root)
    {
        RejectAggregatedMarker(root);
        var (synthetic, dbEpoch, window) = ReadCommon(root);
        var runtimeElement = RequireArray(root, "runtime", "$");
        var waitsElement = RequireArray(root, "waits", "$");

        var runtime = new List<RawRuntimeRow>();
        var runtimeIndex = 0;
        foreach (var item in runtimeElement.EnumerateArray())
        {
            var path = $"$.runtime[{runtimeIndex++}]";
            var row = RequireObject(item, path);
            runtime.Add(new RawRuntimeRow(
                RequirePositiveInt64(row, "interval_id", path),
                RequirePositiveInt64(row, "query_id", path),
                RequirePositiveInt64(row, "plan_id", path),
                RequireNonNegativeInt32(row, "execution_type", path),
                RequirePositiveInt64(row, "count_executions", path),
                RequireNonNegativeDouble(row, "avg_cpu_time", path),
                RequireNonNegativeDouble(row, "avg_duration", path),
                RequireNonNegativeDouble(row, "avg_logical_io_reads", path)));
        }

        var waits = new List<RawWaitRow>();
        var waitIndex = 0;
        foreach (var item in waitsElement.EnumerateArray())
        {
            var path = $"$.waits[{waitIndex++}]";
            var row = RequireObject(item, path);
            waits.Add(new RawWaitRow(
                RequirePositiveInt64(row, "interval_id", path),
                RequirePositiveInt64(row, "plan_id", path),
                RequireNonNegativeInt32(row, "execution_type", path),
                RequireNonEmptyString(RequireProperty(row, "category", path), $"{path}.category"),
                RequireNonNegativeDouble(row, "total_query_wait_time_ms", path)));
        }

        return new RawWorkloadBatch(synthetic, dbEpoch, window, runtime, waits);
    }

    private static AggregatedWorkloadBatch ReadAggregatedRoot(JsonElement root)
    {
        if (root.TryGetProperty("input_kind", out var inputKind))
        {
            var kind = RequireNonEmptyString(inputKind, "$.input_kind");
            if (!string.Equals(kind, "aggregated_milliseconds", StringComparison.Ordinal))
            {
                throw new WorkloadValidationException(
                    $"Expected input_kind 'aggregated_milliseconds' but found '{kind}'.");
            }
        }

        var (synthetic, dbEpoch, window) = ReadCommon(root);
        var runtimeElement = RequireArray(root, "runtime", "$");
        var waitsElement = RequireArray(root, "waits", "$");

        var runtime = new List<AggregatedRuntimeRow>();
        var runtimeIndex = 0;
        foreach (var item in runtimeElement.EnumerateArray())
        {
            var path = $"$.runtime[{runtimeIndex++}]";
            var row = RequireObject(item, path);
            runtime.Add(new AggregatedRuntimeRow(
                RequirePositiveInt64(row, "interval_id", path),
                RequirePositiveInt64(row, "query_id", path),
                RequirePositiveInt64(row, "plan_id", path),
                RequireNonNegativeInt32(row, "execution_type", path),
                RequirePositiveInt64(row, "calls", path),
                RequireNonNegativeDouble(row, "cpu_ms", path),
                RequireNonNegativeDouble(row, "duration_ms", path),
                RequireNonNegativeDouble(row, "read_pages", path)));
        }

        var waits = new List<AggregatedWaitRow>();
        var waitIndex = 0;
        foreach (var item in waitsElement.EnumerateArray())
        {
            var path = $"$.waits[{waitIndex++}]";
            var row = RequireObject(item, path);
            waits.Add(new AggregatedWaitRow(
                RequirePositiveInt64(row, "interval_id", path),
                RequirePositiveInt64(row, "plan_id", path),
                RequireNonNegativeInt32(row, "execution_type", path),
                RequireNonNegativeInt32(row, "wait_category", path),
                RequireNonEmptyString(RequireProperty(row, "category_name", path), $"{path}.category_name"),
                RequireNonNegativeDouble(row, "wait_ms", path)));
        }

        return new AggregatedWorkloadBatch(synthetic, dbEpoch, window, runtime, waits);
    }

    private static void RejectAggregatedMarker(JsonElement root)
    {
        if (!root.TryGetProperty("input_kind", out var inputKind))
        {
            return;
        }

        var kind = RequireNonEmptyString(inputKind, "$.input_kind");
        if (!string.Equals(kind, "raw_microseconds", StringComparison.Ordinal))
        {
            throw new WorkloadValidationException(
                $"Expected input_kind 'raw_microseconds' but found '{kind}'.");
        }
    }

    private static (bool Synthetic, string DbEpoch, WorkloadWindow Window) ReadCommon(JsonElement root)
    {
        var synthetic = RequireBoolean(root, "synthetic", "$");
        if (!synthetic)
        {
            throw new WorkloadValidationException("Only synthetic workload inputs are accepted.");
        }

        var dbEpoch = RequireNonEmptyString(RequireProperty(root, "db_epoch", "$"), "$.db_epoch");
        var windowElement = RequireObject(RequireProperty(root, "window", "$"), "$.window");
        var start = RequireUtcDateTime(windowElement, "start_utc", "$.window");
        var end = RequireUtcDateTime(windowElement, "end_utc", "$.window");
        var complete = RequireBoolean(windowElement, "complete", "$.window");
        var window = new WorkloadWindow(start, end, complete);
        window.Validate();
        return (synthetic, dbEpoch, window);
    }

    private static JsonDocument Parse(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch (JsonException exception)
        {
            throw new WorkloadValidationException("Malformed workload JSON.", exception);
        }
    }

    private static JsonDocument Parse(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        try
        {
            return JsonDocument.Parse(json);
        }
        catch (JsonException exception)
        {
            throw new WorkloadValidationException("Malformed workload JSON.", exception);
        }
    }

    private static JsonElement RequireObject(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new WorkloadValidationException($"{path} must be an object.");
        }

        return element;
    }

    private static JsonElement RequireProperty(JsonElement element, string name, string path)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            throw new WorkloadValidationException($"{path}.{name} is required.");
        }

        return value;
    }

    private static JsonElement RequireArray(JsonElement element, string name, string path)
    {
        var value = RequireProperty(element, name, path);
        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new WorkloadValidationException($"{path}.{name} must be an array.");
        }

        return value;
    }

    private static string RequireNonEmptyString(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.String)
        {
            throw new WorkloadValidationException($"{path} must be a string.");
        }

        var value = element.GetString();
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new WorkloadValidationException($"{path} must not be empty.");
        }

        return value;
    }

    private static bool RequireBoolean(JsonElement element, string name, string path)
    {
        var value = RequireProperty(element, name, path);
        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new WorkloadValidationException($"{path}.{name} must be a boolean.");
        }

        return value.GetBoolean();
    }

    private static long RequirePositiveInt64(JsonElement element, string name, string path)
    {
        var value = RequireInteger(element, name, path);
        if (value <= 0)
        {
            throw new WorkloadValidationException($"{path}.{name} must be positive.");
        }

        return value;
    }

    private static int RequireNonNegativeInt32(JsonElement element, string name, string path)
    {
        var value = RequireInteger(element, name, path);
        if (value < 0 || value > int.MaxValue)
        {
            throw new WorkloadValidationException($"{path}.{name} must be a non-negative 32-bit integer.");
        }

        return (int)value;
    }

    private static long RequireInteger(JsonElement element, string name, string path)
    {
        var value = RequireProperty(element, name, path);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var integer))
        {
            throw new WorkloadValidationException($"{path}.{name} must be an integer.");
        }

        return integer;
    }

    private static double RequireNonNegativeDouble(JsonElement element, string name, string path)
    {
        var value = RequireProperty(element, name, path);
        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDouble(out var number))
        {
            throw new WorkloadValidationException($"{path}.{name} must be a number.");
        }

        if (!double.IsFinite(number) || number < 0)
        {
            throw new WorkloadValidationException($"{path}.{name} must be finite and non-negative.");
        }

        return number;
    }

    private static DateTimeOffset RequireUtcDateTime(JsonElement element, string name, string path)
    {
        var value = RequireProperty(element, name, path);
        if (value.ValueKind != JsonValueKind.String)
        {
            throw new WorkloadValidationException($"{path}.{name} must be an ISO 8601 UTC timestamp.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text)
            || !DateTimeOffset.TryParse(
                text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var parsed)
            || parsed.Offset != TimeSpan.Zero)
        {
            throw new WorkloadValidationException($"{path}.{name} must be a UTC timestamp.");
        }

        return parsed;
    }
}
