// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json;

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// Checks the bytes of a request body against a <see cref="RequestBodyRule"/>: strict JSON (no comments, no trailing commas, at most
/// <see cref="MaxDepth"/> levels, no byte order mark) whose root is an object; every property name (compared after unescaping,
/// ordinal) is allowed, appears once and passes its predicate, and every required name is present. It never logs and never throws on
/// malformed input (invalid UTF-8 in a name or a string value is refused too).
/// </summary>
internal static class RequestBodyCheck
{
    internal const int MaxDepth = 4;

    private static readonly byte[] ByteOrderMark = Encoding.UTF8.GetPreamble();

    /// <param name="bytes">The body exactly as it will be sent</param>
    /// <param name="rule">The rule of the route</param>
    internal static bool Passes(byte[] bytes, RequestBodyRule rule)
    {
        if (bytes.AsSpan().StartsWith(ByteOrderMark))
        {
            return false;
        }

        try
        {
            using var document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = MaxDepth });
            return document.RootElement.ValueKind == JsonValueKind.Object && PropertiesPass(document.RootElement, rule);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return false;
        }
    }

    private static bool PropertiesPass(JsonElement root, RequestBodyRule rule)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in root.EnumerateObject())
        {
            if (!seen.Add(property.Name)
                || !rule.Properties.Keys.Contains(property.Name, StringComparer.Ordinal)
                || !rule.Properties[property.Name](property.Value))
            {
                return false;
            }
        }

        return rule.Required.All(seen.Contains);
    }
}
