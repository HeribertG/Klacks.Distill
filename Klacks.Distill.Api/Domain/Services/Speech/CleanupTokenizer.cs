// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Speech;

/// <summary>
/// Splits a German text into the tokens the cleanup guard compares, with every number on both sides turned into its value: words are
/// runs of letters and digits (an apostrophe inside allowed) in lower case; number words become their value
/// (<see cref="GermanNumberWords"/>); digits with a thousands separator (".", "'", "’", a space, a no-break space or a narrow no-break
/// space, in groups of three) and a decimal comma are read as one value ("1.000,5"); a comma before exactly three digits ("50,000") is
/// ambiguous and equals only itself; "minus"/"plus" before a number and a sign right before a digit carry the sign; "X komma Y" is a
/// decimal; a number before "tausend", "hundert" or "million(en)" is multiplied; "H:MM" and "H.MM" are two numbers, but a ":00" or
/// ".00" after a number is dropped (so "15:00" equals 15). "halb", "viertel" and "dreiviertel" at most two tokens before a number are
/// never read as a time; they become idiom tokens that the guard protects.
/// </summary>
public static partial class CleanupTokenizer
{
    private const int PairLength = 2;
    private const int DecimalLength = 3;
    private const int DecimalLastOffset = DecimalLength - 1;
    private const string NumberPrefix = "#";
    private const string AmbiguousPrefix = "#?";
    private const string MinusSign = "-";
    private const string PlusSign = "+";
    private const string TypographicMinus = "−";
    private const string DecimalPoint = ".";
    private const string FullHourDigits = "00";
    private const string ZeroKey = "#0";
    private const char DecimalComma = ',';
    private const char Space = ' ';
    private const int IdiomLookAhead = 2;

    private const string Pattern =
        @"(?<sign>[-+−])?(?<![\w,'’])(?:"
        + @"(?<thou>\d{1,3}(?:(?<sep>[.'’   ])\d{3})(?:\k<sep>\d{3})*(?:,\d+)?)(?!\d|[.,]\d)"
        + @"|(?<amb>\d+,\d{3})(?!\d)"
        + @"|(?<dec>\d+,\d+)"
        + @"|(?<int>\d+)"
        + @")|(?<word>[^\W_]+(?:['’ʼ`][^\W_]+)*)";

    /// <param name="text">The text to split</param>
    public static List<CleanupToken> Tokenize(string text)
    {
        var tokens = new List<CleanupToken>();
        foreach (Match match in TokenPattern().Matches(text))
        {
            if (match.Groups["word"].Success)
            {
                var word = match.Groups["word"].Value;
                var key = word.ToLowerInvariant();
                tokens.Add(GermanNumberWords.ValueOf(key) is { } value
                    ? new CleanupToken(NumberPrefix + value.ToString(CultureInfo.InvariantCulture), word, CleanupTokenKind.Number)
                    : new CleanupToken(key, word, CleanupTokenKind.Word));
                continue;
            }

            tokens.Add(new CleanupToken(NumberKey(match), match.Value, CleanupTokenKind.Number));
        }

        return MarkIdioms(DropFullHours(Merge(tokens)));
    }

    private static string NumberKey(Match match)
    {
        var sign = match.Groups["sign"].Value;
        if (sign == TypographicMinus)
        {
            sign = MinusSign;
        }

        string key;
        if (match.Groups["thou"].Success)
        {
            var parts = match.Groups["thou"].Value.Split(DecimalComma, 2);
            var whole = BigInteger.Parse(AsciiDigits(string.Concat(parts[0].Where(char.IsDigit))), CultureInfo.InvariantCulture);
            key = NumberPrefix + Canonical(whole.ToString(CultureInfo.InvariantCulture), parts.Length > 1 ? AsciiDigits(parts[1]) : string.Empty);
        }
        else if (match.Groups["amb"].Success)
        {
            return AmbiguousPrefix + match.Groups["amb"].Value;
        }
        else if (match.Groups["dec"].Success)
        {
            var parts = match.Groups["dec"].Value.Split(DecimalComma, 2);
            key = NumberPrefix + Canonical(AsciiDigits(parts[0]), AsciiDigits(parts[1]));
        }
        else
        {
            key = NumberPrefix + BigInteger.Parse(AsciiDigits(match.Groups["int"].Value), CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        return sign.Length > 0 ? NumberPrefix + sign + key[NumberPrefix.Length..] : key;
    }

    private static string Canonical(string whole, string fraction)
    {
        var negative = whole.StartsWith(MinusSign, StringComparison.Ordinal);
        var digits = (negative ? whole[MinusSign.Length..] : whole).TrimStart('0');
        var trimmedFraction = fraction.TrimEnd('0');
        var value = (digits.Length == 0 ? "0" : digits) + (trimmedFraction.Length == 0 ? string.Empty : DecimalPoint + trimmedFraction);
        return negative && value != "0" ? MinusSign + value : value;
    }

    private static string AsciiDigits(string digits) =>
        string.Concat(digits.Select(digit => (char)('0' + (int)char.GetNumericValue(digit))));

    private static List<CleanupToken> Merge(List<CleanupToken> tokens)
    {
        var merged = new List<CleanupToken>();
        var index = 0;
        while (index < tokens.Count)
        {
            var token = tokens[index];
            if (token.Kind == CleanupTokenKind.Word
                && (token.Key == SpeechCleanupWords.Minus || token.Key == SpeechCleanupWords.Plus)
                && index + 1 < tokens.Count
                && tokens[index + 1].Kind == CleanupTokenKind.Number
                && !HasSignOrAmbiguity(tokens[index + 1].Key))
            {
                var sign = token.Key == SpeechCleanupWords.Minus ? MinusSign : PlusSign;
                var next = tokens[index + 1];
                merged.Add(new CleanupToken(NumberPrefix + sign + next.Key[NumberPrefix.Length..], token.Text + Space + next.Text, CleanupTokenKind.Number));
                index += PairLength;
                continue;
            }

            if (token.Kind == CleanupTokenKind.Number
                && index + DecimalLastOffset < tokens.Count
                && tokens[index + 1].Key == SpeechCleanupWords.DecimalWord
                && tokens[index + DecimalLastOffset].Kind == CleanupTokenKind.Number
                && SignedInteger().IsMatch(token.Key)
                && PlainInteger().IsMatch(tokens[index + DecimalLastOffset].Key))
            {
                var after = tokens[index + DecimalLastOffset];
                var fraction = after.Text.All(char.IsDigit) ? AsciiDigits(after.Text) : after.Key[NumberPrefix.Length..];
                merged.Add(new CleanupToken(
                    NumberPrefix + Canonical(token.Key[NumberPrefix.Length..], fraction),
                    string.Join(Space, token.Text, tokens[index + 1].Text, after.Text),
                    CleanupTokenKind.Number));
                index += DecimalLength;
                continue;
            }

            if (token.Kind == CleanupTokenKind.Number
                && index + 1 < tokens.Count
                && PlainInteger().IsMatch(token.Key)
                && MultiplierOf(tokens[index + 1].Text) is { } factor)
            {
                var product = BigInteger.Parse(token.Key[NumberPrefix.Length..], CultureInfo.InvariantCulture) * factor;
                merged.Add(new CleanupToken(
                    NumberPrefix + product.ToString(CultureInfo.InvariantCulture), token.Text + Space + tokens[index + 1].Text, CleanupTokenKind.Number));
                index += PairLength;
                continue;
            }

            merged.Add(token);
            index++;
        }

        return merged;
    }

    private static bool HasSignOrAmbiguity(string key) =>
        key.StartsWith(NumberPrefix + MinusSign, StringComparison.Ordinal)
        || key.StartsWith(NumberPrefix + PlusSign, StringComparison.Ordinal)
        || key.StartsWith(AmbiguousPrefix, StringComparison.Ordinal);

    private static long? MultiplierOf(string text)
    {
        var word = text.ToLowerInvariant();
        foreach (var (multiplier, factor) in SpeechCleanupWords.Multipliers)
        {
            if (word == multiplier)
            {
                return factor;
            }
        }

        return null;
    }

    private static List<CleanupToken> DropFullHours(List<CleanupToken> tokens) =>
        tokens
            .Where((token, index) => !(token.Key == ZeroKey && token.Text == FullHourDigits && index > 0
                && tokens[index - 1].Kind == CleanupTokenKind.Number))
            .ToList();

    private static List<CleanupToken> MarkIdioms(List<CleanupToken> tokens)
    {
        for (var index = 0; index < tokens.Count; index++)
        {
            var token = tokens[index];
            if (token.Kind == CleanupTokenKind.Word
                && SpeechCleanupWords.IdiomWords.Contains(token.Key)
                && tokens.Skip(index + 1).Take(IdiomLookAhead).Any(ahead => ahead.Kind == CleanupTokenKind.Number))
            {
                tokens[index] = token with { Kind = CleanupTokenKind.Idiom };
            }
        }

        return tokens;
    }

    [GeneratedRegex(Pattern, RegexOptions.CultureInvariant)]
    private static partial Regex TokenPattern();

    [GeneratedRegex(@"^#-?\d+\z", RegexOptions.CultureInvariant)]
    private static partial Regex SignedInteger();

    [GeneratedRegex(@"^#\d+\z", RegexOptions.CultureInvariant)]
    private static partial Regex PlainInteger();
}
