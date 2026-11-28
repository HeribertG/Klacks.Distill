// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that turns the Message-ID header of a mail into the form Distill stores: "&lt;left@right&gt;", where the left part
/// and a host-like right part are RFC 5322 atext characters separated by single dots, and a literal right part is "[...]" of
/// printable ASCII without brackets or backslash. One pair of angle brackets around the raw value is accepted and surrounding white
/// space is trimmed; anything else (comments, spaces, control or non-ASCII characters, a second "@", more than
/// <see cref="FieldLimits.InternetMessageIdLength"/> characters with brackets) gives null. Microsoft Graph compares against the
/// bracket form. <see cref="IsGmailSearchSafe"/> is the stricter alphabet for a Gmail search, so no Gmail search operator can be
/// formed from a sender-chosen id.
/// </summary>
public static partial class InternetMessageIdRule
{
    private const char Open = '<';
    private const char Close = '>';
    private const int BracketCount = 2;

    public static string? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var value = raw.Trim();
        if (value.Length >= BracketCount && value[0] == Open && value[^1] == Close)
        {
            value = value[1..^1];
        }

        if (value.Length + BracketCount > FieldLimits.InternetMessageIdLength || !MessageIdPattern().IsMatch(value))
        {
            return null;
        }

        return $"{Open}{value}{Close}";
    }

    public static string WithoutBrackets(string normalized) => normalized[1..^1];

    public static bool IsGmailSearchSafe(string normalized) => GmailSearchPattern().IsMatch(WithoutBrackets(normalized));

    [GeneratedRegex(
        @"\A[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*@(?:[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+(?:\.[A-Za-z0-9!#$%&'*+/=?^_`{|}~-]+)*|\[[\x21-\x5A\x5E-\x7E]*\])\z",
        RegexOptions.CultureInvariant)]
    private static partial Regex MessageIdPattern();

    [GeneratedRegex(@"\A[A-Za-z0-9._%+=$-]+@[A-Za-z0-9.-]+\z", RegexOptions.CultureInvariant)]
    private static partial Regex GmailSearchPattern();
}
