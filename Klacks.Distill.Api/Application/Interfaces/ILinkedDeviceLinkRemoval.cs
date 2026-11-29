// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// Ends the pending links of an account that is being removed, before the removal takes the account's lock.
/// </summary>
public interface ILinkedDeviceLinkRemoval
{
    /// <summary>
    /// Ends every pending link of the account as Cancelled: a helper that has not reported a linked device gets <c>cancelLink</c>, one
    /// that has gets <c>unlink</c> (the new device is the owner's, and he is deleting the account); the helper is ended and its store
    /// folder deleted. A link whose result is being stored is waited for (it is adopted or refused by the supervisor).
    /// </summary>
    Task EndLinksOfAccountAsync(Guid accountId);
}
