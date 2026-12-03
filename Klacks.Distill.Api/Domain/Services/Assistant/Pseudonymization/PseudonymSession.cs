// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// The masking session of one turn, or of one MCP call: the dictionary built for it and the map of the tokens it mints. Tokens are
/// numbered by first appearance across everything the turn service gives it, so a name that came back in round two has the same token as
/// in round one. Given a map that outlives the session (the map of one MCP token), a later call with a newly
/// built dictionary gives the same person the same token and restores the tokens of earlier calls; without one it starts an empty map. Its string form prints a count only.
/// Not thread-safe, and neither is the map: one turn, or one MCP token's calls one at a time, use it one step at a time.
/// </summary>
/// <param name="dictionary">The names, handles and hosts that are masked</param>
/// <param name="map">The map the tokens are minted in and restored from</param>
public sealed class PseudonymSession(PseudonymDictionary dictionary, PseudonymMap map) : IPseudonymSession
{
    private readonly PseudonymMap _map = map;

    /// <param name="dictionary">The names, handles and hosts that are masked</param>
    public PseudonymSession(PseudonymDictionary dictionary)
        : this(dictionary, new PseudonymMap())
    {
    }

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

    public string PseudonymizeRestored(string restored)
    {
        var surfaces = FirstTokenPerSurface();
        if (surfaces.Count == 0 || string.IsNullOrEmpty(restored))
        {
            return PseudonymizeText(restored);
        }

        var alternatives = surfaces.Keys.OrderByDescending(surface => surface.Length).Select(Boundaried);
        var builder = new StringBuilder(restored.Length);
        var position = 0;
        foreach (Match match in new Regex(string.Join('|', alternatives), RegexOptions.CultureInvariant).Matches(restored))
        {
            builder.Append(PseudonymizeText(restored[position..match.Index])).Append(surfaces[match.Value]);
            position = match.Index + match.Length;
        }

        return builder.Append(PseudonymizeText(restored[position..])).ToString();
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

    private static string Boundaried(string surface)
    {
        var before = char.IsLetterOrDigit(surface[0]) ? @"(?<![\p{L}\p{N}])" : string.Empty;
        var after = char.IsLetterOrDigit(surface[^1]) ? @"(?:(?![\p{L}\p{N}])|(?=s(?![\p{L}\p{N}])))" : string.Empty;
        return before + Regex.Escape(surface) + after;
    }

    private Dictionary<string, string> FirstTokenPerSurface()
    {
        var surfaces = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (token, surface) in _map.Minted)
        {
            if (surface.Length > 0)
            {
                surfaces.TryAdd(surface, token);
            }
        }

        return surfaces;
    }
}
