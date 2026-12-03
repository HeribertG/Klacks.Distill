// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// The pseudonyms of one turn, or of one MCP token's calls one at a time, in memory only and never stored. Pattern values (mail, phone,
/// web address, IBAN, AHV, reference) are numbered per kind in order of first appearance; a name entry gets one number from the same
/// counter as the names, the first time it is emitted, and from then on its whole name and its name parts can be restored. A name
/// entry is known by its surface (ordinal), not by the object, so a dictionary built again for a later call gives the same person the
/// same number; a name part the entry carries that was not minted yet is minted when the entry is emitted again. A token is restored
/// only when this map minted it, so a code the model invents, or one the owner typed, is unknown. When a kind runs out of numbers the
/// map throws <see cref="PseudonymOrdinalLimitException"/>; <see cref="HighestOrdinal"/> lets a caller that keeps the map start a new
/// one before that. The map is not thread-safe: one turn uses it one step at a time. Its string form prints a count and never a value.
/// </summary>

using System.Globalization;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public sealed class PseudonymMap
{
    private readonly Dictionary<(PseudonymKind Kind, string Value), int> _patternOrdinals = new();
    private readonly Dictionary<string, int> _entryOrdinals = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _reverse = new(StringComparer.Ordinal);
    private readonly List<(string Token, string Surface)> _minted = [];
    private readonly int[] _counters = new int[Enum.GetValues<PseudonymKind>().Length];

    public int TokenCount => _reverse.Count;

    public int HighestOrdinal => _counters.Max();

    public string TokenFor(PseudonymKind kind, string value)
    {
        if (!_patternOrdinals.TryGetValue((kind, value), out var ordinal))
        {
            ordinal = NextOrdinal(kind);
            _patternOrdinals[(kind, value)] = ordinal;
            Mint(Token(kind, ordinal), value);
        }

        return Token(kind, ordinal);
    }

    public string TokenFor(PseudonymEntry entry, int partNumber)
    {
        if (!_entryOrdinals.TryGetValue(entry.Surface, out var ordinal))
        {
            ordinal = NextOrdinal(PseudonymKind.Name);
            _entryOrdinals[entry.Surface] = ordinal;
            Mint(Token(PseudonymKind.Name, ordinal), entry.Surface);
        }

        var baseToken = Token(PseudonymKind.Name, ordinal);
        foreach (var (number, word) in entry.Parts)
        {
            var partToken = PartToken(baseToken, number);
            if (!_reverse.ContainsKey(partToken))
            {
                Mint(partToken, word);
            }
        }

        return partNumber == 0 ? baseToken : PartToken(baseToken, partNumber);
    }

    public bool TryRestore(string canonicalToken, out string surface) => _reverse.TryGetValue(canonicalToken, out surface!);

    internal IReadOnlyList<(string Token, string Surface)> Minted => _minted;

    public override string ToString() => $"{nameof(PseudonymMap)} (tokens = {TokenCount})";

    private void Mint(string token, string surface)
    {
        _reverse[token] = surface;
        _minted.Add((token, surface));
    }

    private int NextOrdinal(PseudonymKind kind)
    {
        var next = ++_counters[(int)kind];
        if (next > PseudonymDefaults.MaxOrdinal)
        {
            throw new PseudonymOrdinalLimitException();
        }

        return next;
    }

    private static string PartToken(string baseToken, int partNumber) =>
        baseToken + PseudonymDefaults.TokenSeparator + partNumber.ToString(CultureInfo.InvariantCulture);

    private static string Token(PseudonymKind kind, int ordinal) =>
        PseudonymDefaults.PrefixOf(kind) + PseudonymDefaults.TokenSeparator + ordinal.ToString(PseudonymDefaults.OrdinalFormat, CultureInfo.InvariantCulture);
}
