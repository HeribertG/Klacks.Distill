// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One protected change announced from a restricted session, in <c>pending_security_change</c>: only the intent (what and, for a
/// passkey, which one), never a secret; the change itself is sent again by the session once it is released. At most one row per kind
/// and target. A row is released from <see cref="EffectiveUtc"/> for <see cref="RecoveryRestrictionDefaults.ValidityHours"/> hours
/// (<see cref="IsReleasedAt"/>, <see cref="ReleasedAt"/>) and open until its validity ends (<see cref="OpenAt"/>); a sign-in the restriction does not cover deletes every
/// row.
/// </summary>
public class PendingSecurityChange
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    public SignInEventKind Kind { get; set; }

    public Guid TargetId { get; set; }

    public DateTime RequestedUtc { get; set; }

    public DateTime EffectiveUtc { get; set; }

    /// <summary>The last reminder sent: 0 none, <see cref="RecoveryRestrictionDefaults.FirstReminderStage"/> or
    /// <see cref="RecoveryRestrictionDefaults.LastReminderStage"/>.</summary>
    public short RemindersSent { get; set; }

    /// <summary>The reminder due at <paramref name="nowUtc"/> for a change that still waits: 0 none.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public short ReminderStageAt(DateTime nowUtc) =>
        EffectiveUtc <= nowUtc ? (short)0
        : nowUtc >= EffectiveUtc.AddHours(-RecoveryRestrictionDefaults.LastReminderHoursBefore) ? RecoveryRestrictionDefaults.LastReminderStage
        : nowUtc >= RequestedUtc.AddHours(RecoveryRestrictionDefaults.FirstReminderHours) ? RecoveryRestrictionDefaults.FirstReminderStage
        : (short)0;

    /// <param name="nowUtc">The moment the state is taken at</param>
    public bool IsReleasedAt(DateTime nowUtc) =>
        EffectiveUtc <= nowUtc && nowUtc < EffectiveUtc.AddHours(RecoveryRestrictionDefaults.ValidityHours);

    /// <summary>The query form of <see cref="IsReleasedAt"/>.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<PendingSecurityChange, bool>> ReleasedAt(DateTime nowUtc)
    {
        var releasedAfterUtc = nowUtc.AddHours(-RecoveryRestrictionDefaults.ValidityHours);
        return change => change.EffectiveUtc <= nowUtc && change.EffectiveUtc > releasedAfterUtc;
    }

    /// <summary>Waiting or released, not yet past its validity (the query form).</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<PendingSecurityChange, bool>> OpenAt(DateTime nowUtc)
    {
        var releasedAfterUtc = nowUtc.AddHours(-RecoveryRestrictionDefaults.ValidityHours);
        return change => change.EffectiveUtc > releasedAfterUtc;
    }

    public override string ToString() => $"{nameof(PendingSecurityChange)} {Kind}";
}
