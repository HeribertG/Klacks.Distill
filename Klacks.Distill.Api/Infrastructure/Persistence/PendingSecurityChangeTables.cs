// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Domain.Services;

namespace Klacks.Distill.Api.Infrastructure.Persistence;

/// <summary>
/// The table <c>pending_security_change</c>: one row per kind and target (unique), a kind from the six that can wait on the recovery way
/// (<see cref="SecurityAlertTriggers.Waiting"/>), and an effective time after the request.
/// </summary>
public static class PendingSecurityChangeTables
{
    public const string Table = "pending_security_change";
    public const string KindTargetIndexName = "ix_pending_security_change_kind_target_id";
    public const string OwnerIndexName = "ix_pending_security_change_owner_id";
    public const string KindName = "ck_pending_security_change_kind";
    public const string TimesName = "ck_pending_security_change_times";

    public static string Kind { get; } =
        $"kind IN ({string.Join(", ", SecurityAlertTriggers.Waiting.Select(kind => (int)kind).Order().Select(kind => kind.ToString(CultureInfo.InvariantCulture)))})";

    public static string Times { get; } = "effective_utc > requested_utc";
}
