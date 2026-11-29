// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one normalisation of a mail domain before any comparison: trimmed, trailing dots removed, converted to its IDNA ASCII form with
/// the STD3 rules (as the mailbox proposal does), lower case. Anything that is not a host name (empty, an address with "@", a
/// character IDNA refuses) gives null, so it never belongs to anything.
/// </summary>
public static class MailDomain
{
    private const char Dot = '.';

    public static string? Normalize(string? raw)
    {
        var trimmed = raw?.Trim().TrimEnd(Dot);
        if (string.IsNullOrEmpty(trimmed))
        {
            return null;
        }

        try
        {
            return new IdnMapping { UseStd3AsciiRules = true }.GetAscii(trimmed).ToLowerInvariant();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
