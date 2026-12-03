// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// Value predicates for a <see cref="RequestBodyRule"/>. None of them throws: a value of another JSON kind is simply refused.
/// </summary>
public static class JsonValueRules
{
    /// <summary>
    /// True only for the JSON literal <c>false</c> (not <c>"false"</c>, <c>0</c> or <c>null</c>).
    /// </summary>
    public static bool IsFalse(JsonElement value) => value.ValueKind == JsonValueKind.False;

    /// <summary>
    /// A predicate that accepts a JSON integer written in its plain form (no fraction, no exponent, no sign on zero) that is one of
    /// <paramref name="allowed"/>.
    /// </summary>
    /// <param name="allowed">The accepted numbers</param>
    public static Func<JsonElement, bool> IsIntegerIn(params int[] allowed)
    {
        var accepted = allowed.ToArray();
        return value => value.ValueKind == JsonValueKind.Number
            && value.TryGetInt32(out var number)
            && accepted.Contains(number)
            && string.Equals(value.GetRawText(), number.ToString(CultureInfo.InvariantCulture), StringComparison.Ordinal);
    }

    /// <summary>
    /// A predicate that accepts a JSON string whose (unescaped) value passes <paramref name="isValue"/>.
    /// </summary>
    /// <param name="isValue">The rule the string must pass</param>
    public static Func<JsonElement, bool> IsStringMatching(Func<string, bool> isValue) =>
        value => value.ValueKind == JsonValueKind.String && value.GetString() is { } text && isValue(text);

    /// <summary>
    /// A predicate that accepts a JSON array of exactly these strings, in this order (ordinal comparison).
    /// </summary>
    /// <param name="expected">The strings the array must hold</param>
    public static Func<JsonElement, bool> IsExactStringArray(params string[] expected)
    {
        var items = expected.ToArray();
        return value => value.ValueKind == JsonValueKind.Array
            && value.GetArrayLength() == items.Length
            && value.EnumerateArray().Zip(items).All(pair =>
                pair.First.ValueKind == JsonValueKind.String && string.Equals(pair.First.GetString(), pair.Second, StringComparison.Ordinal));
    }
}
