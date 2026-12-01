// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

/// <summary>
/// The immutable name side of the pseudonymisation, built from plain strings by <see cref="PseudonymDictionaryBuilder"/>: folded
/// phrase keys to the entry (and part) they stand for, the first words of those keys for a fast filter, and the handles and hosts
/// that are matched as a whole. It holds the values only to replace them in text on this machine; its string form prints counts.
/// </summary>
/// <param name="phrases">Folded phrase key to what it stands for</param>
/// <param name="firstWords">The folded first word of every phrase key</param>
/// <param name="literals">Handles and hosts, matched as a whole and without regard to case</param>
public sealed class PseudonymDictionary(
    IReadOnlyDictionary<string, PseudonymPhrase> phrases,
    IReadOnlySet<string> firstWords,
    IReadOnlyDictionary<string, PseudonymEntry> literals)
{
    public static PseudonymDictionary Empty { get; } = new(
        new Dictionary<string, PseudonymPhrase>(StringComparer.Ordinal),
        new HashSet<string>(StringComparer.Ordinal),
        new Dictionary<string, PseudonymEntry>(StringComparer.OrdinalIgnoreCase));

    public int PhraseCount => phrases.Count;

    public int LiteralCount => literals.Count;

    public static PseudonymDictionary Build(
        IEnumerable<string> senderNames, IEnumerable<string> addressValues, IEnumerable<string> readableNames) =>
        PseudonymDictionaryBuilder.Build(senderNames, addressValues, readableNames);

    public bool TryGetPhrase(string foldedKey, out PseudonymPhrase phrase) => phrases.TryGetValue(foldedKey, out phrase!);

    public bool IsFirstWord(string foldedWord) => firstWords.Contains(foldedWord);

    public bool TryGetLiteral(string value, out PseudonymEntry entry) => literals.TryGetValue(value, out entry!);

    public override string ToString()
    {
        var builder = new StringBuilder(nameof(PseudonymDictionary));
        return builder.Append(" (phrases = ").Append(PhraseCount).Append(", literals = ").Append(LiteralCount).Append(')').ToString();
    }
}
