// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// What the rest of Distill may ask of the helper supervisor. Task C4b extends it with the connection test and the remote unlink.
/// </summary>
public interface ILinkedDeviceHelpers
{
    IReadOnlyList<LinkedDeviceSessionSnapshot> Snapshot();

    /// <summary>
    /// Marks the account as being removed: from now on every new line of its helper is refused as "account gone" at once, and the
    /// supervisor neither starts nor restarts its helper.
    /// </summary>
    void BeginRemoval(Guid accountId);

    /// <summary>
    /// Lets a helper whose restarts were stopped (crash limit, rejected binary, a terminal state other than "unlinked") start again at
    /// the next tick («Erneut versuchen»).
    /// </summary>
    RestartHelperResult Restart(Guid accountId);

    /// <summary>
    /// Starts a helper on a fresh, private store folder (account id, link id) and asks it to link. Until <see cref="AdoptAsync"/> or
    /// <see cref="EndLink"/>, the supervisor starts no helper of its own for the account. Its link events go to
    /// <paramref name="listener"/>; a message it delivers meanwhile is refused as "account gone" and a deletion is ignored.
    /// </summary>
    Task<LinkSessionOpening> StartLinkSessionAsync(
        LinkSessionRequest request, ILinkSessionListener listener, CancellationToken cancellationToken);

    /// <summary>
    /// Makes a linked helper the running helper of its account, connected for the stay after a link (design D1), with the secret it was
    /// stored with. An older helper of the account still running is ended first; everything that kept the account's helper from
    /// starting (a terminal error such as "sign-in required", the crash count, a rejected binary) is forgotten, because the device is
    /// new. When the account is being removed or Distill is stopping, the helper is ended instead.
    /// </summary>
    Task AdoptAsync(Guid accountId, HelperNetwork network, ILinkedDeviceLinkSession session, string protectedSecret);

    /// <summary>
    /// A link ended without being adopted: the supervisor may start the account's own helper again, and the link's store folder is
    /// deleted.
    /// </summary>
    void EndLink(Guid accountId, Guid linkId);

    /// <summary>
    /// Deletes every store folder of the account except the one of <paramref name="keptLinkId"/> (after a re-link).
    /// </summary>
    void DeleteOtherLinkStores(Guid accountId, Guid keptLinkId);
}
