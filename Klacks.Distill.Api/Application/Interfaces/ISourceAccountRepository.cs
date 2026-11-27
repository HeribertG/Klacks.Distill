// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Self-committing: every write is saved immediately, because the main caller is the background
/// pipeline, which has no request to commit at.
/// </summary>
public interface ISourceAccountRepository
{
    Task AddAsync(SourceAccount account, CancellationToken cancellationToken);

    Task<SourceAccount?> FindAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Removes the account; the database removes its message references and their notes with it.
    /// </summary>
    /// <returns>False when no account has this id</returns>
    Task<bool> RemoveAsync(Guid accountId, CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListAsync(CancellationToken cancellationToken);

    Task<List<SourceAccount>> ListEnabledAsync(CancellationToken cancellationToken);

    Task SaveSyncStateAsync(
        Guid accountId, long? uidValidity, long? lastSeenUid, string? error, DateTime syncUtc, CancellationToken cancellationToken);

    /// <summary>
    /// Stores the refresh token of a new Microsoft sign-in for an existing Microsoft account, clears the "needs new sign-in" flag and the
    /// last error, pins the mail server to the fixed Microsoft host with TLS (an access token goes only there), and keeps everything else (mailbox position, message references, notes).
    /// </summary>
    /// <returns>False when no Microsoft account has this id</returns>
    Task<bool> SaveRenewedSignInAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the stored secret of a password account (its encrypted password). Flag, last error and mailbox position stay as
    /// they are, and a Microsoft account is never touched.
    /// </summary>
    /// <returns>False when no password account has this id; nothing is written then</returns>
    Task<bool> SavePasswordSecretAsync(Guid accountId, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Replaces only the stored secret, for a refresh token that Microsoft rotated, and only while the stored secret is still the one
    /// the refresh was made with. Flag and last error stay as they are.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret the refresh token came from</param>
    /// <returns>False when the account is gone or a new sign-in replaced the secret meanwhile; nothing is written then</returns>
    Task<bool> SaveRotatedSecretAsync(
        Guid accountId, string usedProtectedSecret, string protectedSecret, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the account as needing a new sign-in, and only while the stored secret is still the one Microsoft rejected; nothing
    /// else changes.
    /// </summary>
    /// <param name="usedProtectedSecret">The stored secret the rejected refresh token came from</param>
    /// <returns>False when the account is gone or a new sign-in replaced the secret meanwhile; nothing is written then</returns>
    Task<bool> MarkNeedsSignInAsync(Guid accountId, string usedProtectedSecret, CancellationToken cancellationToken);
}
