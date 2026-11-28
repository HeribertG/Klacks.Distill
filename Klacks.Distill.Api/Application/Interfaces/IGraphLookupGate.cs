// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// One in-memory gate per account in front of Microsoft Graph: at most <see cref="MailOpenLinkDefaults.MaxLookupsPerMinute"/> lookup
/// attempts (counted before the Graph token is resolved, so a token refresh counts too) per rolling
/// <see cref="MailOpenLinkDefaults.LookupWindowSeconds"/> seconds, and closed after Graph throttled until its wait is over
/// (at most <see cref="MailOpenLinkDefaults.MaxRetryAfterSeconds"/>). Lost on restart. Thread-safe.
/// </summary>
public interface IGraphLookupGate
{
    /// <returns>The whole seconds until the gate opens again after a throttle, or null when it is not closed</returns>
    int? ClosedForSeconds(Guid accountId, DateTime nowUtc);

    /// <returns>True and counted when a lookup may be sent now; false when the gate is closed or the minute's budget is used</returns>
    bool TryEnter(Guid accountId, DateTime nowUtc);

    /// <param name="accountId">The throttled account</param>
    /// <param name="nowUtc">Now</param>
    /// <param name="waitSeconds">Graph's Retry-After, or null for <see cref="MailOpenLinkDefaults.DefaultThrottleSeconds"/></param>
    void Close(Guid accountId, DateTime nowUtc, int? waitSeconds);
}
