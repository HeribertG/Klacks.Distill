// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Frozen;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Constants;

/// <summary>
/// The fixed values of the per-turn pseudonymisation of the assistant: the token prefixes and their shape (PREFIX-0001, with an optional
/// -1 name part and an optional possessive s after a name), the neutralised separator that makes foreign token-shaped text unusable
/// as a token, the longest text the stream restorer holds back, the limits of the matchers (name words, letters, digits of the number
/// rules, IBAN length and checksum), the stop list of words that are never taken for a name, and the ceiling of one dictionary pass.
/// MaxPassMilliseconds was measured in the unoptimised AgentBuild configuration (see PseudonymPerformanceTests) and is a ceiling for
/// a slow runner, not a promise.
/// </summary>
public static class PseudonymDefaults
{
    public const string NamePrefix = "NAME";
    public const string MailPrefix = "MAIL";
    public const string PhonePrefix = "TEL";
    public const string UrlPrefix = "URL";
    public const string IbanPrefix = "IBAN";
    public const string AhvPrefix = "AHV";
    public const string ReferencePrefix = "REF";

    public const char TokenSeparator = '-';
    public const char NeutralisedSeparator = '‑';
    public const char PossessiveEnding = 's';
    public const int TokenDigits = 4;
    public const string OrdinalFormat = "D4";
    public const int MaxOrdinal = 9999;
    public const int LongestPrefixChars = 4;
    public const int MaxHoldbackChars = LongestPrefixChars + 1 + TokenDigits + 1 + 1 + 1;

    public const int MaxPhraseWords = 4;
    public const int MinimumNameLetters = 3;
    public const int MaxEntryChars = 200;
    public const int MinimumAddressChars = 3;

    public const int MinimumPhoneDigits = 9;
    public const int MinimumReferenceDigits = 8;
    public const int MinimumCardDigits = 13;
    public const int MaximumCardDigits = 19;
    public const int MinimumIbanLength = 15;
    public const int MaximumIbanLength = 34;
    public const int IbanModulus = 97;
    public const int IbanRemainder = 1;
    public const int IbanLetterOffset = 10;
    public const int IbanCheckRotation = 4;
    public const int DecimalBase = 10;
    public const int TwoDigitBase = 100;
    public const int LuhnModulus = 10;
    public const int LuhnDoubleFactor = 2;
    public const int LuhnDoubleBase = 9;
    public const int CompactDateLength = 8;
    public const int CompactDateMinYear = 1900;
    public const int CompactDateMaxYear = 2100;
    public const int CompactDateYearDigits = 4;
    public const int CompactDateMonthDigits = 2;
    public const string CompactDateFormat = "yyyyMMdd";

    public const int MaxPassMilliseconds = 2000;

    public const string OrdinalLimitError = "The pseudonym numbers of this turn are used up; the request is not sent.";
    public const string UnmaskedValueRefusedError = "The request still holds a value that should have been masked. The request was not sent.";
    public const string ImageRefusedError = "Pseudonymisation is active and this request carries an image, which cannot be pseudonymised. The request was not sent.";

    public static readonly IReadOnlyList<string> AllPrefixes =
        [NamePrefix, MailPrefix, PhonePrefix, UrlPrefix, IbanPrefix, AhvPrefix, ReferencePrefix];

    public static readonly FrozenSet<string> StopWords = new[]
    {
        "team", "support", "info", "information", "service", "services", "newsletter", "news", "admin", "administrator", "noreply",
        "notifications", "notification", "mail", "mailer", "hello", "hallo", "office", "kontakt", "contact", "sales", "billing",
        "invoice", "accounts", "account", "security", "system", "postmaster", "robot", "bot", "help", "alert", "alerts", "update",
        "updates", "marketing", "shop", "store", "online", "customer", "kundendienst", "kundenservice", "the", "und", "and", "von",
        "der", "die", "das", "van", "de", "la", "le", "les", "des", "del", "della", "dei", "inc", "ltd", "gmbh", "corp", "company",
    }.ToFrozenSet(StringComparer.Ordinal);

    public static string PrefixOf(PseudonymKind kind) => kind switch
    {
        PseudonymKind.Name => NamePrefix,
        PseudonymKind.Mail => MailPrefix,
        PseudonymKind.Phone => PhonePrefix,
        PseudonymKind.Url => UrlPrefix,
        PseudonymKind.Iban => IbanPrefix,
        PseudonymKind.Ahv => AhvPrefix,
        PseudonymKind.Reference => ReferencePrefix,
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static bool TryKindOf(string prefix, out PseudonymKind kind)
    {
        foreach (var candidate in Enum.GetValues<PseudonymKind>())
        {
            if (string.Equals(PrefixOf(candidate), prefix, StringComparison.Ordinal))
            {
                kind = candidate;
                return true;
            }
        }

        kind = default;
        return false;
    }
}
