// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Services;

/// <summary>
/// The backlog rule of a chat account: its boundary is the moment the account was connected (<see cref="SourceAccount.CreatedUtc"/>,
/// whole seconds, less a clock margin), written once at its first pass attempt; messages from the <see cref="SlackDefaults.InitialBackfillDays"/> before
/// it are its backlog, of which at most <see cref="SlackDefaults.FirstRunBacklogMessages"/> are ever captured; the backlog is open
/// while that budget is not used, it was not closed by a full walk and <see cref="SlackDefaults.BacklogOpenDays"/> have not passed
/// since the boundary. Messages after the boundary are not backlog.
/// </summary>
internal static class ChatBacklog
{
    internal static bool IsOpen(SourceAccount account, DateTime nowUtc) => Remaining(account, nowUtc) > 0;

    internal static int Remaining(SourceAccount account, DateTime nowUtc) =>
        account.ChatBacklogClosedUtc is null && !HasExpired(account, nowUtc)
            ? Math.Max(0, SlackDefaults.FirstRunBacklogMessages - account.ChatBacklogTaken)
            : 0;

    /// <summary>
    /// True once <see cref="SlackDefaults.BacklogOpenDays"/> have passed since the account's boundary: its backlog is closed by time,
    /// whatever is left of the budget.
    /// </summary>
    internal static bool HasExpired(SourceAccount account, DateTime nowUtc) =>
        nowUtc >= BoundaryOf(account, nowUtc).AddDays(SlackDefaults.BacklogOpenDays);

    /// <summary>
    /// The account's boundary, or the given time (whole seconds) for an account read without a stored one (a reader called on its own).
    /// </summary>
    internal static DateTime BoundaryOf(SourceAccount account, DateTime nowUtc) => account.ChatBacklogBoundaryUtc ?? WholeSeconds(nowUtc);

    /// <summary>
    /// The boundary an account gets at its first pass attempt: the moment it was connected, whole seconds, less
    /// <see cref="SlackDefaults.BacklogBoundaryClockMarginSeconds"/>, because that moment comes from Distill's clock and message
    /// timestamps from the source's: a clock running ahead must make slightly more count as new, never less.
    /// </summary>
    internal static DateTime BoundaryFor(DateTime connectedUtc) =>
        WholeSeconds(connectedUtc).AddSeconds(-SlackDefaults.BacklogBoundaryClockMarginSeconds);

    internal static DateTime WindowStart(DateTime boundaryUtc) => boundaryUtc.AddDays(-SlackDefaults.InitialBackfillDays);

    internal static DateTime WholeSeconds(DateTime utc) => new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
}
