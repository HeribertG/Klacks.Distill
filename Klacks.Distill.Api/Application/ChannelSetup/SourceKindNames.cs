// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.ChannelSetup;

/// <summary>
/// Reads a source kind from its exact name only: the case must match, and numbers, comma lists, signs and blanks are refused.
/// </summary>
public static class SourceKindNames
{
    public static bool TryParseExact(string? value, out SourceKind kind)
    {
        kind = default;
        return value is not null
            && Enum.TryParse(value, ignoreCase: false, out kind)
            && Enum.IsDefined(kind)
            && string.Equals(kind.ToString(), value, StringComparison.Ordinal);
    }
}
