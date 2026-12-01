// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

/// <summary>
/// Finds the values that need no dictionary: web addresses (with a scheme or www, or a host with a path such as example.com/path; a
/// host without a path is a file name as often as an address and is left), mail addresses (letters of any script), IBANs (checksum checked), Swiss AHV numbers, card numbers
/// (Luhn checked), phone numbers (start with + or 0, at least nine digits, never a date range) and long digit runs (eight digits or
/// more, never a calendar date written as yyyyMMdd). A web address is found before a mail address so an address inside a link stays
/// part of the link. Matches never overlap; the earlier rule in this order wins. Dates, amounts, times and short numbers stay.
/// Ported from Klacks.Api (mail and phone rules), extended with the other kinds.
/// @param text - The text to scan
/// </summary>

using System.Globalization;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Services.Assistant.Pseudonymization;

public static partial class PseudonymPatterns
{
    private const string UrlTrailingPunctuation = ".,;:!?";

    public static IReadOnlyList<PseudonymPatternMatch> Find(string text)
    {
        var matches = new List<PseudonymPatternMatch>();
        if (string.IsNullOrEmpty(text))
        {
            return matches;
        }

        var covered = new bool[text.Length];
        FindUrls(text, matches, covered);
        Collect(MailPattern().Matches(text), PseudonymKind.Mail, matches, covered);
        FindIbans(text, matches, covered);
        Collect(AhvPattern().Matches(text), PseudonymKind.Ahv, matches, covered);
        FindCards(text, matches, covered);
        FindPhones(text, matches, covered);
        FindReferences(text, matches, covered);
        matches.Sort((left, right) => left.Index.CompareTo(right.Index));
        return matches;
    }

    private static void FindUrls(string text, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match match in UrlPattern().Matches(text))
        {
            var length = match.Length;
            while (length > 0 && UrlTrailingPunctuation.Contains(text[match.Index + length - 1]))
            {
                length--;
            }

            if (length > match.Groups["scheme"].Length)
            {
                TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Url, match.Index, length));
            }
        }

        foreach (Match match in BareUrlPattern().Matches(text))
        {
            var length = match.Length;
            while (length > 0 && UrlTrailingPunctuation.Contains(text[match.Index + length - 1]))
            {
                length--;
            }

            if (length > match.Groups["host"].Length + 1)
            {
                TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Url, match.Index, length));
            }
        }
    }

    private static void FindIbans(string text, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match candidate in IbanCandidatePattern().Matches(text))
        {
            for (var end = candidate.Length; end > 0; end--)
            {
                if (!char.IsAsciiLetterOrDigit(candidate.Value[end - 1]))
                {
                    continue;
                }

                var next = candidate.Index + end;
                if (next < text.Length && char.IsLetterOrDigit(text[next]))
                {
                    continue;
                }

                if (PseudonymChecksums.IsValidIban(candidate.Value[..end].Replace(" ", string.Empty, StringComparison.Ordinal)))
                {
                    TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Iban, candidate.Index, end));
                    break;
                }
            }
        }
    }

    private static void FindCards(string text, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match candidate in CardPattern().Matches(text))
        {
            var digits = Digits(candidate.Value);
            if (digits.Length >= PseudonymDefaults.MinimumCardDigits && digits.Length <= PseudonymDefaults.MaximumCardDigits
                && PseudonymChecksums.IsValidLuhn(digits))
            {
                TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Reference, candidate.Index, candidate.Length));
            }
        }
    }

    private static void FindPhones(string text, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match candidate in PhoneCandidatePattern().Matches(text))
        {
            if (IsPhone(candidate.Value))
            {
                TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Phone, candidate.Index, candidate.Length));
            }
        }
    }

    private static void FindReferences(string text, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match run in DigitRunPattern().Matches(text))
        {
            if (!IsCompactDate(run.Value))
            {
                TryAdd(matches, covered, new PseudonymPatternMatch(PseudonymKind.Reference, run.Index, run.Length));
            }
        }
    }

    private static bool IsPhone(string value)
    {
        var digits = Digits(value);
        return (value.StartsWith('+') || value.StartsWith('0'))
            && digits.Length >= PseudonymDefaults.MinimumPhoneDigits
            && !DatePattern().IsMatch(value);
    }

    private static bool IsCompactDate(string digits) =>
        digits.Length == PseudonymDefaults.CompactDateLength
        && DateOnly.TryParseExact(digits, PseudonymDefaults.CompactDateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
        && date.Year >= PseudonymDefaults.CompactDateMinYear && date.Year <= PseudonymDefaults.CompactDateMaxYear;

    private static string Digits(string value) => new(value.Where(char.IsAsciiDigit).ToArray());

    private static void Collect(MatchCollection found, PseudonymKind kind, List<PseudonymPatternMatch> matches, bool[] covered)
    {
        foreach (Match match in found)
        {
            TryAdd(matches, covered, new PseudonymPatternMatch(kind, match.Index, match.Length));
        }
    }

    private static void TryAdd(List<PseudonymPatternMatch> matches, bool[] covered, PseudonymPatternMatch candidate)
    {
        for (var i = candidate.Index; i < candidate.Index + candidate.Length; i++)
        {
            if (covered[i])
            {
                return;
            }
        }

        for (var i = candidate.Index; i < candidate.Index + candidate.Length; i++)
        {
            covered[i] = true;
        }

        matches.Add(candidate);
    }

    [GeneratedRegex(@"(?<![\p{L}\p{N}@])(?<scheme>https?://|www\.)[^\s<>""'\])}]{1,2000}", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UrlPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}@._%+\-/:])(?<host>(?:[\p{L}\p{N}](?:[\p{L}\p{N}\-]{0,61}[\p{L}\p{N}])?\.)+\p{L}{2,24})/[^\s<>""'\])}]{1,2000}", RegexOptions.CultureInvariant)]
    private static partial Regex BareUrlPattern();

    [GeneratedRegex(@"(?<![\w.%+\-])[\p{L}\p{N}._%+\-]{1,64}@[\p{L}\p{N}\-]{1,63}(?:\.[\p{L}\p{N}\-]{1,63}){0,3}\.\p{L}{2,24}(?![\w\-])", RegexOptions.CultureInvariant)]
    private static partial Regex MailPattern();

    [GeneratedRegex(@"(?<![\p{L}\p{N}])[A-Za-z]{2}\d{2}(?: ?[A-Za-z0-9]){11,30}", RegexOptions.CultureInvariant)]
    private static partial Regex IbanCandidatePattern();

    [GeneratedRegex(@"(?<![\d.])756\.\d{4}\.\d{4}\.\d{2}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex AhvPattern();

    [GeneratedRegex(@"(?<!\d)\d{4}(?:[ \-]\d{3,6}){2,3}(?:[ \-]\d{1,4})?(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex CardPattern();

    [GeneratedRegex(@"(?<![\w+\-./@])(?<!\d:)(?<!::)\+?\d[\d \-()/]{5,30}\d(?![\w\-@:/])", RegexOptions.CultureInvariant)]
    private static partial Regex PhoneCandidatePattern();

    [GeneratedRegex(@"(?<!\d)\d{1,2}[/\-]\d{1,2}[/\-]\d{2,4}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"(?<!\d)\d{8,}(?!\d)", RegexOptions.CultureInvariant)]
    private static partial Regex DigitRunPattern();
}
