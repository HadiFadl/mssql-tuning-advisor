using System.Text.Json;

namespace Advisor.Core.Rules;

/// <summary>
/// Reads the optional pre-bound diagnostic case metadata from a synthetic fixture.
/// It never reads reference/fixtures/expected.json as an input source and never parses SQL.
/// </summary>
public static class DiagnosticCaseJsonReader
{
    public static DiagnosticCase? ReadCase(string json)
    {
        var cases = ReadCases(json);
        if (cases.Count == 0)
        {
            return null;
        }

        if (cases.Count > 1)
        {
            throw new DiagnosticValidationException("Fixture contains multiple diagnostic cases; use ReadCases.");
        }

        return cases.Values.Single();
    }

    public static DiagnosticCase? ReadCase(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var document = Parse(stream);
        return ReadCaseRoot(document.RootElement);
    }

    public static IReadOnlyDictionary<long, DiagnosticCase> ReadCases(string json)
    {
        using var document = Parse(json);
        return ReadCasesRoot(document.RootElement);
    }

    public static IReadOnlyDictionary<long, DiagnosticCase> ReadCases(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        using var document = Parse(stream);
        return ReadCasesRoot(document.RootElement);
    }

    private static DiagnosticCase? ReadCaseRoot(JsonElement rootElement)
    {
        var cases = ReadCasesRoot(rootElement);
        if (cases.Count == 0)
        {
            return null;
        }

        if (cases.Count > 1)
        {
            throw new DiagnosticValidationException("Fixture contains multiple diagnostic cases; use ReadCases.");
        }

        return cases.Values.Single();
    }

    private static IReadOnlyDictionary<long, DiagnosticCase> ReadCasesRoot(JsonElement rootElement)
    {
        var root = RequireObject(rootElement, "$");
        if (!root.TryGetProperty("synthetic", out var syntheticElement)
            || syntheticElement.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new DiagnosticValidationException("$.synthetic is required and must be a boolean.");
        }

        if (!syntheticElement.GetBoolean())
        {
            throw new DiagnosticValidationException("Only synthetic diagnostic cases are accepted.");
        }

        var cases = new Dictionary<long, DiagnosticCase>();
        if (root.TryGetProperty("case", out var single) && single.ValueKind != JsonValueKind.Null)
        {
            var parsed = ReadCaseObject(RequireObject(single, "$.case"), "$.case");
            if (!cases.TryAdd(parsed.QueryId, parsed))
            {
                throw new DiagnosticValidationException($"Duplicate diagnostic case for query {parsed.QueryId}.");
            }
        }

        if (root.TryGetProperty("cases", out var multiple) && multiple.ValueKind != JsonValueKind.Null)
        {
            if (multiple.ValueKind != JsonValueKind.Array)
            {
                throw new DiagnosticValidationException("$.cases must be an array.");
            }

            var index = 0;
            foreach (var item in multiple.EnumerateArray())
            {
                var path = $"$.cases[{index++}]";
                var parsed = ReadCaseObject(RequireObject(item, path), path);
                if (!cases.TryAdd(parsed.QueryId, parsed))
                {
                    throw new DiagnosticValidationException($"Duplicate diagnostic case for query {parsed.QueryId}.");
                }
            }
        }

        return cases;
    }

    private static DiagnosticCase ReadCaseObject(JsonElement element, string path)
    {
        var queryId = RequirePositiveInt64(element, "query_id", path);
        var indexes = ReadOptionalIndexes(element, path);
        var evidence = ReadOptionalEvidence(element, path);

        return new DiagnosticCase
        {
            QueryId = queryId,
            ObjectId = ReadOptionalPositiveInt64(element, "object_id", path),
            CatalogComplete = ReadOptionalBoolean(element, "catalog_complete", path),
            SchemaCurrent = ReadOptionalBoolean(element, "schema_current", path),
            EligibleRowstore = ReadOptionalBoolean(element, "eligible_rowstore", path),
            Bound = ReadOptionalBoolean(element, "bound", path),
            AccessCostConfirmed = ReadOptionalBoolean(element, "access_cost_confirmed", path),
            ResidualYear = ReadOptionalBoolean(element, "residual_year", path),
            UtcDatetime2 = ReadOptionalBoolean(element, "utc_datetime2", path),
            ValidatedYearDomain = ReadOptionalBoolean(element, "validated_year_domain", path),
            BlockingEvidence = ReadOptionalBoolean(element, "blocking_evidence", path),
            ClusteredKey = ReadOptionalPositiveInt32Array(element, "clustered_key", path),
            EqualityColumn = ReadOptionalPositiveInt32(element, "equality_column", path),
            RangeColumn = ReadOptionalPositiveInt32(element, "range_column", path),
            Projection = ReadOptionalPositiveInt32Array(element, "projection", path),
            Indexes = indexes,
            Evidence = evidence,
        };
    }

    private static IReadOnlyList<ExistingIndexDefinition>? ReadOptionalIndexes(JsonElement element, string path)
    {
        if (!TryGetOptionalProperty(element, "indexes", path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new DiagnosticValidationException($"{path}.indexes must be an array.");
        }

        var indexes = new List<ExistingIndexDefinition>();
        var index = 0;
        foreach (var item in value.EnumerateArray())
        {
            var itemPath = $"{path}.indexes[{index++}]";
            var row = RequireObject(item, itemPath);
            indexes.Add(new ExistingIndexDefinition
            {
                Name = ReadOptionalString(row, "name", itemPath),
                Keys = ReadOptionalPositiveInt32Array(row, "keys", itemPath),
                Includes = ReadOptionalPositiveInt32Array(row, "includes", itemPath),
                Enabled = ReadOptionalBoolean(row, "enabled", itemPath),
                Filtered = ReadOptionalBoolean(row, "filtered", itemPath),
                Hypothetical = ReadOptionalBoolean(row, "hypothetical", itemPath),
                Unique = ReadOptionalBoolean(row, "unique", itemPath),
                PrimaryKey = ReadOptionalBoolean(row, "primary_key", itemPath),
                IsClustered = ReadOptionalBoolean(row, "clustered", itemPath),
                FilterDefinition = ReadOptionalString(row, "filter_definition", itemPath),
            });
        }

        return indexes;
    }

    private static IReadOnlyDictionary<string, string>? ReadOptionalEvidence(JsonElement element, string path)
    {
        if (!TryGetOptionalProperty(element, "evidence", path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            throw new DiagnosticValidationException($"{path}.evidence must be an object.");
        }

        var evidence = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var property in value.EnumerateObject())
        {
            if (string.IsNullOrWhiteSpace(property.Name))
            {
                throw new DiagnosticValidationException($"{path}.evidence contains an empty id.");
            }

            if (property.Value.ValueKind != JsonValueKind.String)
            {
                throw new DiagnosticValidationException(
                    $"{path}.evidence.{property.Name} must be a string.");
            }

            var statement = property.Value.GetString();
            if (string.IsNullOrWhiteSpace(statement))
            {
                throw new DiagnosticValidationException(
                    $"{path}.evidence.{property.Name} must not be empty.");
            }

            evidence[property.Name] = statement!;
        }

        return evidence;
    }

    private static bool TryGetOptionalProperty(
        JsonElement element,
        string name,
        string path,
        out JsonElement value)
    {
        if (!element.TryGetProperty(name, out value))
        {
            return false;
        }

        return true;
    }

    private static bool? ReadOptionalBoolean(JsonElement element, string name, string path)
    {
        if (!TryGetOptionalProperty(element, name, path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
        {
            throw new DiagnosticValidationException($"{path}.{name} must be a boolean.");
        }

        return value.GetBoolean();
    }

    private static string? ReadOptionalString(JsonElement element, string name, string path)
    {
        if (!TryGetOptionalProperty(element, name, path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new DiagnosticValidationException($"{path}.{name} must be a string.");
        }

        var text = value.GetString();
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new DiagnosticValidationException($"{path}.{name} must not be empty.");
        }

        return text;
    }

    private static int? ReadOptionalPositiveInt32(JsonElement element, string name, string path)
    {
        var value = ReadOptionalPositiveInt64(element, name, path);
        if (!value.HasValue)
        {
            return null;
        }

        if (value.Value > int.MaxValue)
        {
            throw new DiagnosticValidationException($"{path}.{name} is outside the supported 32-bit column id range.");
        }

        return (int)value.Value;
    }

    private static long? ReadOptionalPositiveInt64(JsonElement element, string name, string path)
    {
        if (!TryGetOptionalProperty(element, name, path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var integer) || integer <= 0)
        {
            throw new DiagnosticValidationException($"{path}.{name} must be a positive integer.");
        }

        return integer;
    }

    private static long RequirePositiveInt64(JsonElement element, string name, string path)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            throw new DiagnosticValidationException($"{path}.{name} is required.");
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt64(out var integer) || integer <= 0)
        {
            throw new DiagnosticValidationException($"{path}.{name} must be a positive integer.");
        }

        return integer;
    }

    private static IReadOnlyList<int>? ReadOptionalPositiveInt32Array(
        JsonElement element,
        string name,
        string path)
    {
        if (!TryGetOptionalProperty(element, name, path, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            throw new DiagnosticValidationException($"{path}.{name} must be an array.");
        }

        var values = new List<int>();
        var index = 0;
        foreach (var item in value.EnumerateArray())
        {
            var itemPath = $"{path}.{name}[{index++}]";
            if (item.ValueKind != JsonValueKind.Number
                || !item.TryGetInt32(out var integer)
                || integer <= 0)
            {
                throw new DiagnosticValidationException($"{itemPath} must be a positive 32-bit integer.");
            }

            values.Add(integer);
        }

        return values;
    }

    private static JsonElement RequireObject(JsonElement element, string path)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            throw new DiagnosticValidationException($"{path} must be an object.");
        }

        return element;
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
            throw new DiagnosticValidationException("Malformed diagnostic case JSON.", exception);
        }
    }

    private static JsonDocument Parse(Stream stream)
    {
        try
        {
            return JsonDocument.Parse(stream);
        }
        catch (JsonException exception)
        {
            throw new DiagnosticValidationException("Malformed diagnostic case JSON.", exception);
        }
    }
}
