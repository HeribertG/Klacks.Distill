// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One urgent situation the detector sees right now: its kind, a key made of ids and dates only (never a name or a text) that tells
/// two situations of one kind apart, and how long after the first sighting it may be reported. Nothing else travels from the
/// detector to the ledger, so nothing else can reach a message.
/// </summary>
/// <param name="Kind">What kind of situation it is</param>
/// <param name="SubjectKey">Ids and dates only, lower-case letters, digits, colon and hyphen</param>
/// <param name="DueAfter">The time from the first sighting until the situation may be reported; zero for an immediate one</param>
public sealed record OwnerNotificationCondition(OwnerNotificationKind Kind, string SubjectKey, TimeSpan DueAfter)
{
    public override string ToString() => $"{nameof(OwnerNotificationCondition)} {Kind}";
}
