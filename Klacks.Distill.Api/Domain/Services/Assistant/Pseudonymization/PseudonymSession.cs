// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// The masking session of one turn: the dictionary built for it and the map of the tokens it minted. Tokens are numbered by first
/// appearance across everything the turn service gives it, so a name that came back in round two has the same token as in round one.
/// Its string form prints a count only. Not thread-safe: one turn uses it one step at a time.
/// </summary>
/// <param name="dictionary">The names, handles and hosts that are masked</param>
public sealed class PseudonymSession(PseudonymDictionary dictionary) : IPseudonymSession
{
    private readonly PseudonymMap _map = new();

    public bool IsActive => true;

    public string PseudonymizeText(string raw) => PseudonymTextPseudonymizer.Pseudonymize(raw, dictionary, _map);

    public string PseudonymizeIdentity(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return raw;
        }

        var masked = PseudonymizeText(raw);
        return _map.TryRestore(masked, out _) ? masked : _map.TokenFor(PseudonymKind.Name, raw);
    }

    public bool ContainsUnmaskedValue(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return false;
        }

        if (PseudonymPatterns.Find(text).Any(match => match.Kind != PseudonymKind.Reference))
        {
            return true;
        }

        var patternsOnly = new PseudonymMap();
        PseudonymTextPseudonymizer.Pseudonymize(text, PseudonymDictionary.Empty, patternsOnly);
        var withDictionary = new PseudonymMap();
        PseudonymTextPseudonymizer.Pseudonymize(text, dictionary, withDictionary);
        return withDictionary.TokenCount > patternsOnly.TokenCount;
    }

    public JsonNode? PseudonymizeValues(object? raw, bool distillAuthored)
    {
        Func<string, string> onString = PseudonymizeText;
        return PseudonymValueWalker.Walk(raw, distillAuthored ? static text => text : onString);
    }

    public IReadOnlyDictionary<string, object?> RestoreValues(IReadOnlyDictionary<string, object?> arguments, out bool refused) =>
        PseudonymValueWalker.RestoreArguments(arguments, _map, out refused);

    public string RestoreText(string text) => PseudonymRestorer.RestoreText(text, _map, out _);

    public PseudonymStreamRestorer CreateStreamRestorer() => new(_map);

    public override string ToString() => $"{nameof(PseudonymSession)} ({_map})";
}
