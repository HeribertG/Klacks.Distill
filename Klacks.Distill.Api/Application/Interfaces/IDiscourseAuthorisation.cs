// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The Discourse device authorisation, held by Distill's backend: start (probe the forum, request a device code with a fresh RSA key
/// pair and nonce), poll (ask the forum at most once per interval, decrypt and protect the key, identify its owner) and end. Pending
/// attempts live in memory only; the device code, the nonce and the private key never leave the backend.
/// </summary>
public interface IDiscourseAuthorisation
{
    /// <summary>
    /// Starts an attempt on a normalised forum host.
    /// </summary>
    /// <param name="host">The normalised forum host</param>
    /// <param name="options">What the owner chose for a new account</param>
    /// <param name="renewAccountId">The account whose key is renewed, or null for a new account</param>
    /// <param name="clientId">The stored client id of a renewed account, or null for a new one</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<DiscourseAuthorisationStart> StartAsync(
        string host, DiscourseAuthorisationOptions options, Guid? renewAccountId, string? clientId, CancellationToken cancellationToken);

    /// <summary>
    /// Polls an attempt; null when the attempt is unknown or already ended.
    /// </summary>
    /// <param name="attemptId">The attempt id</param>
    /// <param name="nowUtc">The time of the poll</param>
    /// <param name="cancellationToken">Cancels the call</param>
    Task<DiscoursePollOutcome?> PollAsync(Guid attemptId, DateTime nowUtc, CancellationToken cancellationToken);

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
