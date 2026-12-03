// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Proves what a Misskey access token can do with one read-only request each: the notification list (one item, never marking
/// anything read) and the chat history (one partner). A failure is a result, never an exception; only a cancellation by the caller
/// propagates. Never logs the host or the token.
/// </summary>
public interface IMisskeyTokenProbe
{
    /// <summary>
    /// Asks for one notification with the token.
    /// </summary>
    /// <param name="accountId">The account the probe belongs to; <see cref="Guid.Empty"/> before the account exists</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<MisskeyTokenProbeAnswer> ProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken);

    /// <summary>
    /// Asks for the chat history of one partner with the token; true only for a readable answer.
    /// </summary>
    /// <param name="accountId">The account the probe belongs to</param>
    /// <param name="host">The normalised server host</param>
    /// <param name="token">The plain access token</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<bool> ChatProbeAsync(Guid accountId, string host, string token, CancellationToken cancellationToken);
}
