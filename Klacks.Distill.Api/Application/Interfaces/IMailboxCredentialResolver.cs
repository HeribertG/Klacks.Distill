// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Produces the login credential of an account from its stored secret. A broken secret or an unreachable Microsoft is a status,
/// never an exception; a cancellation by the caller and a failure to store a rotated refresh token propagate.
/// </summary>
public interface IMailboxCredentialResolver
{
    Task<MailboxCredentialResolution> ResolveAsync(SourceAccount account, CancellationToken cancellationToken);

    /// <summary>
    /// Drops the cached access token of the account after the mail server rejected it, so the next resolution refreshes.
    /// </summary>
    void DiscardRejectedAccessToken(Guid accountId);
}
