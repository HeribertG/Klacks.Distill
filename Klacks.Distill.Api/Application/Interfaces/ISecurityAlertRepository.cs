// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The security alerts in the event ledger (<c>owner_notification_event</c>, kind <c>Security</c>): which log rows already have an
/// alert, how many alerts of one group were reported in a window, and the claim of alerts before a delivery and its release. A claim
/// marks the alert reported and resolved in one step, so a reported alert never stays open; a release makes it open and due again.
/// </summary>
public interface ISecurityAlertRepository
{
    /// <summary>The keys of every security alert (in any state) whose log row occurred at or after <paramref name="sinceUtc"/>.</summary>
    /// <param name="sinceUtc">The earliest moment of the log row</param>
    Task<IReadOnlySet<string>> ListKeysSinceAsync(DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>
    /// How many messages carried security alerts whose key starts with <paramref name="keyPrefix"/> at or after <paramref name="sinceUtc"/>:
    /// the distinct claim times (a summary of many alerts is one message).
    /// </summary>
    /// <param name="keyPrefix">The prefix of the group of alerts</param>
    /// <param name="sinceUtc">The start of the window</param>
    Task<int> CountReportedSinceAsync(string keyPrefix, DateTime sinceUtc, CancellationToken cancellationToken);

    /// <summary>Marks the open, unreported alerts with these ids reported and resolved now and returns how many it claimed.</summary>
    /// <param name="ids">The alerts of one message</param>
    /// <param name="nowUtc">The current instant</param>
    Task<int> ClaimAsync(IReadOnlyList<Guid> ids, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>Makes claimed alerts open, unreported and due at <paramref name="dueUtc"/> again.</summary>
    /// <param name="ids">The alerts of the message that did not leave</param>
    /// <param name="dueUtc">When they may be tried again</param>
    Task ReleaseAsync(IReadOnlyList<Guid> ids, DateTime dueUtc, CancellationToken cancellationToken);
}
