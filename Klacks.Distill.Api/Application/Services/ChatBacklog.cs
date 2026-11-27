// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The backlog rule of a chat account: its boundary is the start of its first pass attempt (whole seconds, set once); messages from
/// the <see cref="SlackDefaults.InitialBackfillDays"/> before it are its backlog, of which at most
/// <see cref="SlackDefaults.FirstRunBacklogMessages"/> are ever captured; the backlog is open while that budget is not used and it was
/// not closed by a full walk. Everything after the boundary is read completely.
/// </summary>
internal static class ChatBacklog
{
    internal static bool IsOpen(SourceAccount account) => Remaining(account) > 0;

    internal static int Remaining(SourceAccount account) =>
        account.ChatBacklogClosedUtc is null ? Math.Max(0, SlackDefaults.FirstRunBacklogMessages - account.ChatBacklogTaken) : 0;

    /// <summary>
    /// The account's boundary, or the given time (whole seconds) for an account whose first attempt is the current one.
    /// </summary>
    internal static DateTime BoundaryOf(SourceAccount account, DateTime nowUtc) => account.ChatBacklogBoundaryUtc ?? WholeSeconds(nowUtc);

    internal static DateTime WindowStart(DateTime boundaryUtc) => boundaryUtc.AddDays(-SlackDefaults.InitialBackfillDays);

    internal static DateTime WholeSeconds(DateTime utc) => new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
}
