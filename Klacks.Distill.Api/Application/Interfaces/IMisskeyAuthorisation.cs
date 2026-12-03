// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The Misskey MiAuth authorisation, held by Distill's backend: start (probe the server, make a fresh session and build the consent
/// address), poll (check the session at most once per interval, protect the token at once, prove it reads notifications) and end.
/// Pending attempts live in memory only; the session and the token never leave the backend except the session inside the consent
/// address handed to the owner.
/// </summary>
public interface IMisskeyAuthorisation
{
    /// <summary>
    /// Starts an attempt on a normalised server host.
    /// </summary>
    /// <param name="host">The normalised server host</param>
    /// <param name="options">What the owner chose for a new account</param>
    /// <param name="renewAccountId">The account whose token is renewed, or null for a new account</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<MisskeyAuthorisationStart> StartAsync(
        string host, MisskeyAuthorisationOptions options, Guid? renewAccountId, CancellationToken cancellationToken);

    /// <summary>
    /// Polls an attempt; null when the attempt is unknown or already ended.
    /// </summary>
    /// <param name="attemptId">The attempt id</param>
    /// <param name="nowUtc">The time of the poll</param>
    /// <param name="cancellationToken">Cancels the call; the one-shot session check itself is never cancelled by it</param>
    Task<MisskeyPollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Takes an authorised attempt out of the pending set before its outcome is stored. True exactly once: when the attempt was still
    /// pending. False when it was cancelled or ended meanwhile; then nothing may be stored.
    /// </summary>
    /// <param name="attemptId">The attempt id</param>
    bool Complete(Guid attemptId);

    /// <summary>
    /// Ends an attempt the owner cancelled; an unknown id is ignored.
    /// </summary>
    /// <param name="attemptId">The attempt id</param>
    void Cancel(Guid attemptId);
}
