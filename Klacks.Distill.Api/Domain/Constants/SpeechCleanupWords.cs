// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The German word lists of the cleanup guard: the fillers that may always be dropped, the correction words that open a
/// self-correction ("nee", "ich meine"), the date words a repair may put in place of another one, the words of a time idiom that are
/// never read as a number ("halb acht"), and the number words with the articles and list words that are never numbers. German only:
/// the cleanup runs for German speech only.
/// </summary>
public static class SpeechCleanupWords
{
    public static readonly FrozenSet<string> Fillers = new[]
    {
        "äh", "ähm", "äähm", "ääh", "ähh", "öh", "öhm", "ehm", "hm", "hmm", "mhm", "mh", "em", "eh", "uh", "uhm",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> CorrectionWords = new[]
    {
        "nee", "nein", "quatsch", "sorry", "falsch", "warte", "korrektur",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly string[][] CorrectionPhrases = [["ich", "meine"], ["besser", "gesagt"]];

    public static readonly FrozenSet<string> DateWords = new[]
    {
        "montag", "dienstag", "mittwoch", "donnerstag", "freitag", "samstag", "sonnabend", "sonntag",
        "januar", "jänner", "februar", "märz", "april", "mai", "juni", "juli", "august", "september", "oktober", "november", "dezember",
        "heute", "morgen", "übermorgen", "gestern", "vorgestern",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> IdiomWords = new[] { "halb", "viertel", "dreiviertel" }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenSet<string> Articles = new[]
    {
        "ein", "eine", "einen", "einem", "einer", "eines",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenDictionary<string, int> Units = new Dictionary<string, int>
    {
        ["ein"] = 1, ["eins"] = 1, ["zwei"] = 2, ["zwo"] = 2, ["drei"] = 3, ["vier"] = 4, ["fünf"] = 5, ["sechs"] = 6, ["sieben"] = 7,
        ["acht"] = 8, ["neun"] = 9,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly FrozenDictionary<string, int> Teens = new Dictionary<string, int>
    {
        ["zehn"] = 10, ["elf"] = 11, ["zwölf"] = 12, ["dreizehn"] = 13, ["vierzehn"] = 14, ["fünfzehn"] = 15, ["sechzehn"] = 16,
        ["siebzehn"] = 17, ["achtzehn"] = 18, ["neunzehn"] = 19,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly FrozenDictionary<string, int> Tens = new Dictionary<string, int>
    {
        ["zwanzig"] = 20, ["dreißig"] = 30, ["dreissig"] = 30, ["vierzig"] = 40, ["fünfzig"] = 50, ["sechzig"] = 60, ["siebzig"] = 70,
        ["achtzig"] = 80, ["neunzig"] = 90,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly (string Word, long Factor)[] Multipliers =
    [
        ("millionen", 1_000_000), ("million", 1_000_000), ("tausend", 1000), ("hundert", 100),
    ];

    public static readonly FrozenSet<string> OneBeforeMultiplier = new[] { "ein", "eine" }.ToFrozenSet(StringComparer.Ordinal);

    public static readonly FrozenDictionary<string, int> IrregularOrdinalStems = new Dictionary<string, int>
    {
        ["erst"] = 1, ["dritt"] = 3, ["siebt"] = 7, ["siebent"] = 7, ["acht"] = 8,
    }.ToFrozenDictionary(StringComparer.Ordinal);

    public static readonly string[] OrdinalEndings = ["e", "en", "er", "es", "em"];

    public const string OrdinalStemLarge = "st";
    public const string OrdinalStemSmall = "t";
    public const int OrdinalLargeFrom = 20;
    public const string ListWordEnding = "tens";
    public const string CompoundJoin = "und";
    public const string ThirtyStem = "dreiss";
    public const string DoubleS = "ss";
    public const string SharpS = "ß";
    public const string Minus = "minus";
    public const string Plus = "plus";
    public const string DecimalWord = "komma";
}
