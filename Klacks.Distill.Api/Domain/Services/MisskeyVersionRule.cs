// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The rule on the version a Misskey server reports: the bearer header is understood from <see cref="MinimumBearerVersion"/> on. A
/// version is too old only when it parses as <c>X.Y.Z</c> (digits only, an optional <c>-</c> or <c>+</c> suffix ignored) and is below
/// that minimum. Anything that does not parse (a fork's own numbering, an empty text) is not called too old.
/// </summary>
public static class MisskeyVersionRule
{
    public const string MinimumBearerVersion = "13.14.0";

    private const char Separator = '.';
    private const int PartCount = 3;
    private const int PatchIndex = 2;
    private const int MaxPartDigits = 9;
    private static readonly char[] SuffixStarts = ['-', '+'];

    private static readonly (int Major, int Minor, int Patch) Minimum = Parse(MinimumBearerVersion)!.Value;

    public static bool IsTooOld(string? version)
    {
        var parsed = Parse(version);
        return parsed is not null && parsed.Value.CompareTo(Minimum) < 0;
    }

    private static (int Major, int Minor, int Patch)? Parse(string? version)
    {
        if (string.IsNullOrEmpty(version))
        {
            return null;
        }

        var suffix = version.IndexOfAny(SuffixStarts);
        var parts = (suffix < 0 ? version : version[..suffix]).Split(Separator);
        if (parts.Length != PartCount || parts.Any(part => part.Length == 0 || part.Length > MaxPartDigits || !part.All(char.IsAsciiDigit)))
        {
            return null;
        }

        return (Number(parts[0]), Number(parts[1]), Number(parts[PatchIndex]));
    }

    private static int Number(string digits) => int.Parse(digits, NumberStyles.None, CultureInfo.InvariantCulture);
}
