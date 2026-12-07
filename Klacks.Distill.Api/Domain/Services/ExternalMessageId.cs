// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that builds the external id of a mail message from the folder's UID validity and the message UID, and reads
/// both back. A UID is a positive 32-bit number; anything else does not parse. <see cref="PrefixOf"/> is the start every id of one
/// UID validity shares (the separator included, so validity 7 never matches 71).
/// </summary>
public static class ExternalMessageId
{
    private const char Separator = ':';
    private const int PartCount = 2;

    public static string Build(long uidValidity, long uid) => $"{uidValidity}{Separator}{uid}";

    public static string PrefixOf(long uidValidity) => $"{uidValidity}{Separator}";

    public static bool TryParse(string externalId, out long uidValidity, out long uid)
    {
        uidValidity = 0;
        uid = 0;
        var parts = externalId.Split(Separator);
        if (parts.Length != PartCount
            || !long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var validity)
            || !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var parsedUid)
            || parsedUid == 0)
        {
            return false;
        }

        uidValidity = validity;
        uid = parsedUid;
        return true;
    }
}
