// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// One signed-in device of the owner, in <c>owner_session</c>. Only the lower-case hex SHA-256 of the random session id in the cookie is
/// stored (<see cref="TokenHash"/>), never the id itself. A session is active while it is not revoked, was used within the idle time and
/// is younger than the absolute limit: <see cref="IsActiveAt"/> and <see cref="ActiveAt"/> are the one rule for that (an end that equals
/// the moment counts as ended). <see cref="IsFresh"/> tells whether the last real sign-in lies at most
/// <see cref="OwnerSessionDefaults.FreshMinutes"/> minutes back; <see cref="PasskeyVerifiedUtc"/> is the last moment a passkey proved the
/// owner in this session (a passkey sign-in or a passkey step-up; null when none did), the base of the passkey-only freshness that lifting
/// the locks of the brake needs. <see cref="RecoveryRestricted"/> is set when the session is opened and never changes: true for a sign-in
/// with a recovery code and for a sign-in with a passkey still in its wait (<see cref="OwnerPasskey.UntrustedUntilUtc"/>); such a
/// session may add ways in, but its protected changes wait (see <c>docs/api.md</c>, "Recovery restriction"). The device is named from a closed vocabulary only. The string form names
/// the type and the sign-in method only, so a log line that prints it never shows the hash or the address.
/// </summary>
public class OwnerSession
{
    public Guid Id { get; set; }

    public int OwnerId { get; set; }

    [MaxLength(FieldLimits.SessionTokenHashLength)]
    public string TokenHash { get; set; } = string.Empty;

    public OwnerAuthMethod AuthMethod { get; set; }

    public DateTime CreatedUtc { get; set; }

    public DateTime LastSeenUtc { get; set; }

    public DateTime AuthenticatedUtc { get; set; }

    public DateTime? PasskeyVerifiedUtc { get; set; }

    public bool RecoveryRestricted { get; set; }

    public DateTime IdleExpiresUtc { get; set; }

    public DateTime AbsoluteExpiresUtc { get; set; }

    public DevicePlatform DevicePlatform { get; set; }

    public DeviceBrowser DeviceBrowser { get; set; }

    [MaxLength(FieldLimits.IpAddressLength)]
    public string? CreatedIp { get; set; }

    public DateTime? RevokedUtc { get; set; }

    /// <param name="nowUtc">The moment the state is taken at</param>
    public bool IsActiveAt(DateTime nowUtc) => RevokedUtc is null && IdleExpiresUtc > nowUtc && AbsoluteExpiresUtc > nowUtc;

    /// <summary>The query form of <see cref="IsActiveAt"/>.</summary>
    /// <param name="nowUtc">The moment the state is taken at</param>
    public static Expression<Func<OwnerSession, bool>> ActiveAt(DateTime nowUtc) =>
        session => session.RevokedUtc == null && session.IdleExpiresUtc > nowUtc && session.AbsoluteExpiresUtc > nowUtc;

    /// <param name="authenticatedUtc">The last real sign-in (or, in a later delivery, step-up) of a session</param>
    /// <param name="nowUtc">The moment the freshness is taken at</param>
    public static bool IsFresh(DateTime authenticatedUtc, DateTime nowUtc) =>
        nowUtc - authenticatedUtc <= TimeSpan.FromMinutes(OwnerSessionDefaults.FreshMinutes);

    public override string ToString() => $"{nameof(OwnerSession)} {AuthMethod}";
}
