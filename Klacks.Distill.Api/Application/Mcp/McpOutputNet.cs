// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Assistant;
using Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

namespace Klacks.Distill.Api.Application.Mcp;

/// <summary>
/// The second net at the exit of MCP: after the masking, every string value of the result is checked once more with
/// <see cref="IPseudonymSession.ContainsUnmaskedValue"/>, and a result that still holds a mail address, a phone number or a name of the
/// dictionary is withheld. String values are looked at one by one, so a value is never read as escaped JSON, and so is a key that is not
/// shaped like an identifier (a key made from data, such as a name); identifier keys, numbers and booleans are no text; a value that is exactly a word of a released enum is skipped, and ids are taken out of a value first. A result
/// written by Distill itself (knowledge) and every result of the pass-through session pass unchecked.
/// </summary>
public static partial class McpOutputNet
{
    private static readonly FrozenSet<string> ReleasedEnumWords =
        AssistantNetText.ReleasedEnums.SelectMany(Enum.GetNames).ToFrozenSet(StringComparer.Ordinal);

    /// <param name="session">The masking session of the call</param>
    /// <param name="maskedResult">The result after the masking</param>
    /// <param name="distillAuthored">True when Distill wrote the result itself</param>
    /// <returns>True when the result must not leave</returns>
    public static bool Withholds(IPseudonymSession session, JsonNode? maskedResult, bool distillAuthored)
    {
        if (distillAuthored || !session.IsActive || maskedResult is null)
        {
            return false;
        }

        return StringValues(maskedResult)
            .Where(value => !ReleasedEnumWords.Contains(value))
            .Any(value => session.ContainsUnmaskedValue(AssistantNetText.IdPattern().Replace(value, string.Empty)));
    }

    private static IEnumerable<string> StringValues(JsonNode node) => node switch
    {
        JsonObject jsonObject => jsonObject.Where(property => !IdentifierKey().IsMatch(property.Key)).Select(property => property.Key)
            .Concat(jsonObject.Select(property => property.Value).OfType<JsonNode>().SelectMany(StringValues)),
        JsonArray jsonArray => jsonArray.OfType<JsonNode>().SelectMany(StringValues),
        JsonValue jsonValue when jsonValue.GetValueKind() == JsonValueKind.String => [jsonValue.GetValue<string>()],
        _ => [],
    };

    [GeneratedRegex("^[A-Za-z0-9_]+$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentifierKey();
}
