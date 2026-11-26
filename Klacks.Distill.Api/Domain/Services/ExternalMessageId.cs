// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Services;

/// <summary>
/// The one place that builds the external id of a mail message from the folder's UID validity and the message UID.
/// </summary>
public static class ExternalMessageId
{
    private const char Separator = ':';

    public static string Build(long uidValidity, long uid) => $"{uidValidity}{Separator}{uid}";
}
