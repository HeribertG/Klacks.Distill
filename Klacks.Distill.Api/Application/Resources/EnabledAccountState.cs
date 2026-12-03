// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Resources;

/// <summary>
/// The status of one enabled source account, as the notification detector reads it: id, kind, the sign-in flag, the last error code or
/// exception type name and the time of the last read, never a name or an address. The string form names the type only.
/// </summary>
/// <param name="AccountId">The id of the account</param>
/// <param name="Kind">The kind of source the account reads</param>
/// <param name="NeedsSignIn">True when the account needs a new sign-in</param>
/// <param name="LastError">The code or exception type name of the last failure, or null</param>
/// <param name="LastSyncUtc">When the account was last read, or null when it never was</param>
public sealed record EnabledAccountState(Guid AccountId, SourceKind Kind, bool NeedsSignIn, string? LastError, DateTime? LastSyncUtc)
{
    public override string ToString() => nameof(EnabledAccountState);
}
