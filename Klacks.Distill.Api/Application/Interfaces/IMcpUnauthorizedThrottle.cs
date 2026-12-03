// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Counts failed MCP sign-ins per client address in a fixed window and decides whether a failed attempt is answered 401 or 429. Only a
/// request that failed is counted and asked about, so a valid token always signs in, also from an address whose window is full: Distill
/// listens on this computer only, so all local tools share one address and one failing tool must not lock out the others.
/// </summary>
public interface IMcpUnauthorizedThrottle
{
    /// <summary>
    /// Records one failed sign-in; true when the window of this client was already full, or when the counter already holds the most
    /// addresses it may and this one is new, and the answer is 429 instead of 401.
    /// </summary>
    /// <param name="clientKey">The client's address, or a fixed word when it is unknown</param>
    bool RegisterFailure(string clientKey);
}
