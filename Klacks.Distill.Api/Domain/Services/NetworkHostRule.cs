// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Constants;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The strict rule on the host of a network source that Distill connects to (a Mastodon instance, later a Bluesky server). It
/// accepts a bare host name or <c>https://host</c> with at most one trailing slash and returns the lower-case ASCII host; it refuses
/// any other scheme, user info, port, path, query, fragment, IP literal, single-label name and the suffixes of private or reserved
/// names. It is the first layer; the connect-time check of the HTTP client is the second.
/// </summary>
public static class NetworkHostRule
{
    private const string HttpsPrefix = "https://";
    private const char Slash = '/';
    private const char Dot = '.';
    private const char Hyphen = '-';
    private const string PunycodePrefix = "xn--";
    private const int MaxLabelLength = 63;
    private const int MinLabelCount = 2;
    private const int MinTopLevelLength = 2;

    private static readonly string[] ReservedSuffixes =
        [".local", ".localhost", ".internal", ".lan", ".home.arpa", ".test", ".invalid"];

    private static readonly IdnMapping Idn = new() { UseStd3AsciiRules = true };

    /// <summary>
    /// Returns the bare lower-case ASCII host, or null when the input is not an acceptable public host name.
    /// </summary>
    /// <param name="input">What the owner typed or pasted</param>
    public static string? Normalize(string? input)
    {
        var host = StripScheme(input?.Trim());
        if (string.IsNullOrEmpty(host) || host.Any(character => char.IsWhiteSpace(character) || char.IsControl(character)))
        {
            return null;
        }

        var ascii = ToAscii(host);
        return ascii is not null && IsAcceptable(ascii) ? ascii : null;
    }

    private static string? StripScheme(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return null;
        }

        var rest = value.StartsWith(HttpsPrefix, StringComparison.OrdinalIgnoreCase) ? value[HttpsPrefix.Length..] : value;
        return rest.EndsWith(Slash) ? rest[..^1] : rest;
    }

    private static string? ToAscii(string host)
    {
        try
        {
            return Idn.GetAscii(host).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    private static bool IsAcceptable(string host)
    {
        if (host.Length > FieldLimits.HostLength)
        {
            return false;
        }

        var labels = host.Split(Dot);
        return labels.Length >= MinLabelCount
            && labels.All(IsLabel)
            && IsTopLevel(labels[^1])
            && !ReservedSuffixes.Any(suffix => host.EndsWith(suffix, StringComparison.Ordinal));
    }

    private static bool IsLabel(string label) =>
        label.Length is > 0 and <= MaxLabelLength
        && label[0] != Hyphen
        && label[^1] != Hyphen
        && label.All(character => char.IsAsciiLetterLower(character) || char.IsAsciiDigit(character) || character == Hyphen);

    private static bool IsTopLevel(string label) =>
        label.StartsWith(PunycodePrefix, StringComparison.Ordinal)
        || (label.Length >= MinTopLevelLength && label.All(char.IsAsciiLetterLower));
}
