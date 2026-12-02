// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One situation the owner is told about, in the ledger <c>owner_notification_event</c>. <see cref="SubjectKey"/> holds ids and dates
/// only (never a name or a text) and tells two situations of one kind apart; at most one unresolved row exists per kind and key.
/// <see cref="ConditionSinceUtc"/> is when the condition was first seen, <see cref="DueUtc"/> when it may be reported,
/// <see cref="ReportedUtc"/> when a message that names it was reserved and <see cref="ResolvedUtc"/> when the condition was gone.
/// The string form names the kind and the stage only, never the key.
/// </summary>
public class OwnerNotificationEvent
{
    private const string StageOpen = "Open";
    private const string StageReported = "Reported";
    private const string StageResolved = "Resolved";

    public Guid Id { get; set; }

    public OwnerNotificationKind Kind { get; set; }

    [MaxLength(FieldLimits.NotificationSubjectKeyLength)]
    public string SubjectKey { get; set; } = string.Empty;

    public DateTime ConditionSinceUtc { get; set; }

    public DateTime DueUtc { get; set; }

    public DateTime? ReportedUtc { get; set; }

    public DateTime? ResolvedUtc { get; set; }

    public override string ToString() =>
        $"{nameof(OwnerNotificationEvent)} {Kind} {(ResolvedUtc is not null ? StageResolved : ReportedUtc is not null ? StageReported : StageOpen)}";
}
