// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Builds the masking dictionary from plain strings. Sender names become phrases (the whole name, matched without regard to case) and
/// name parts (a capitalised word of a name of two or more words; a part that belongs to one name only gets that name's token with
/// the word number, a part that several names share gets a token of its own). Words of the stop list, names of fewer than three
/// letters, names that are only stop words, mail addresses and phone numbers (the patterns take those), and the readable names of
/// verified services are left out. Handles and hosts (no white space, with @ . : or /) are kept as whole values; plain words among
/// the address values (account user names) are treated like sender names. Where two names fold to the same key the first one given
/// (the newest) wins.
/// </summary>

using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

internal static class PseudonymDictionaryBuilder
{
    private const int StopWordFoldMode = 1;
    private const int MinimumWordsForNameParts = 2;
    private const string AddressCharacters = "@.:/";
    private const string LiteralTrailingPunctuation = ".:,;/";

    internal static PseudonymDictionary Build(
        IEnumerable<string> senderNames, IEnumerable<string> addressValues, IEnumerable<string> readableNames)
    {
        var readable = ReadableKeys(readableNames);
        var phrases = new Dictionary<string, PseudonymPhrase>(StringComparer.Ordinal);
        var literals = new Dictionary<string, PseudonymEntry>(StringComparer.OrdinalIgnoreCase);
        var candidates = new Dictionary<string, List<PartCandidate>>(StringComparer.Ordinal);

        var names = new List<string>(senderNames);
        foreach (var raw in addressValues)
        {
            var value = Normalize(raw);
            if (value.Length < PseudonymDefaults.MinimumAddressChars || value.Length > PseudonymDefaults.MaxEntryChars)
            {
                continue;
            }

            if (IsAddressLike(value))
            {
                AddLiteral(value, literals);
            }
            else
            {
                names.Add(value);
            }
        }

        foreach (var name in names)
        {
            AddName(name, readable, phrases, candidates);
        }

        ResolveParts(phrases, candidates);
        var firstWords = new HashSet<string>(phrases.Keys.Select(FirstWordOf), StringComparer.Ordinal);
        return new PseudonymDictionary(phrases, firstWords, literals);
    }

    private static void AddName(
        string raw, HashSet<string> readable, Dictionary<string, PseudonymPhrase> phrases, Dictionary<string, List<PartCandidate>> candidates)
    {
        var surface = Normalize(raw);
        if (surface.Length == 0 || surface.Length > PseudonymDefaults.MaxEntryChars || IsWholePattern(surface))
        {
            return;
        }

        var words = PseudonymWords.Split(surface);
        if (words.Count == 0 || words.All(word => IsStopWord(word.Value)))
        {
            return;
        }

        var keys = PseudonymWords.PhraseKeys(surface, PseudonymDefaults.MaxPhraseWords, PseudonymDefaults.MinimumNameLetters);
        if (keys.Any(key => readable.Contains(key) || phrases.ContainsKey(key)))
        {
            return;
        }

        var parts = new Dictionary<int, string>();
        var entry = new PseudonymEntry(surface, parts);
        foreach (var key in keys)
        {
            phrases[key] = new PseudonymPhrase(entry, 0, words.Count == 1 && char.IsUpper(words[0].Value[0]));
        }

        if (words.Count < MinimumWordsForNameParts)
        {
            return;
        }

        for (var number = 1; number <= words.Count; number++)
        {
            var word = words[number - 1].Value;
            if (!IsEligiblePart(word, readable))
            {
                continue;
            }

            foreach (var key in FoldedKeys(word))
            {
                if (!candidates.TryGetValue(key, out var list))
                {
                    list = [];
                    candidates[key] = list;
                }

                list.Add(new PartCandidate(entry, parts, number, word));
            }
        }
    }

    private static void ResolveParts(Dictionary<string, PseudonymPhrase> phrases, Dictionary<string, List<PartCandidate>> candidates)
    {
        var sharedByWord = new Dictionary<string, PseudonymEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, list) in candidates)
        {
            if (phrases.ContainsKey(key))
            {
                continue;
            }

            var first = list[0];
            if (list.All(candidate => ReferenceEquals(candidate.Entry, first.Entry)))
            {
                first.Parts[first.Number] = first.Word;
                phrases[key] = new PseudonymPhrase(first.Entry, first.Number, true);
                continue;
            }

            if (!sharedByWord.TryGetValue(first.Word, out var shared))
            {
                shared = new PseudonymEntry(first.Word, new Dictionary<int, string>());
                sharedByWord[first.Word] = shared;
            }

            phrases[key] = new PseudonymPhrase(shared, 0, true);
        }
    }

    private static void AddLiteral(string value, Dictionary<string, PseudonymEntry> literals)
    {
        var trimmed = value.TrimEnd(LiteralTrailingPunctuation.ToCharArray());
        if (trimmed.Length < PseudonymDefaults.MinimumAddressChars || IsWholePattern(trimmed) || literals.ContainsKey(trimmed))
        {
            return;
        }

        literals[trimmed] = new PseudonymEntry(trimmed, new Dictionary<int, string>());
    }

    private static HashSet<string> ReadableKeys(IEnumerable<string> readableNames)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var name in readableNames)
        {
            foreach (var key in PseudonymWords.PhraseKeys(name, PseudonymDefaults.MaxPhraseWords, 1))
            {
                keys.Add(key);
            }
        }

        return keys;
    }

    private static bool IsEligiblePart(string word, HashSet<string> readable) =>
        word.Count(char.IsLetter) >= PseudonymDefaults.MinimumNameLetters
        && char.IsUpper(word[0])
        && !IsStopWord(word)
        && !FoldedKeys(word).Any(readable.Contains);

    private static bool IsStopWord(string word) =>
        PseudonymDefaults.StopWords.Contains(PseudonymWords.Fold(word, StopWordFoldMode));

    private static IEnumerable<string> FoldedKeys(string word) =>
        Enumerable.Range(0, PseudonymWords.FoldModeCount).Select(mode => PseudonymWords.Fold(word, mode)).Distinct();

    private static bool IsAddressLike(string value) =>
        !value.Any(char.IsWhiteSpace) && value.IndexOfAny(AddressCharacters.ToCharArray()) >= 0;

    private static bool IsWholePattern(string value)
    {
        var matches = PseudonymPatterns.Find(value);
        return matches.Count == 1 && matches[0].Index == 0 && matches[0].Length == value.Length;
    }

    private static string FirstWordOf(string key)
    {
        var end = key.IndexOfAny([PseudonymWords.SpaceGap, PseudonymWords.CommaGap]);
        return end < 0 ? key : key[..end];
    }

    private static string Normalize(string? raw) =>
        string.IsNullOrWhiteSpace(raw) ? string.Empty : string.Join(' ', raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private sealed class PartCandidate(PseudonymEntry entry, Dictionary<int, string> parts, int number, string word)
    {
        public PseudonymEntry Entry { get; } = entry;

        public Dictionary<int, string> Parts { get; } = parts;

        public int Number { get; } = number;

        public string Word { get; } = word;

        public override string ToString() => nameof(PartCandidate);
    }
}
