// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// What the rest of Distill may ask of the helper supervisor: the helper and session lists, the connection test, the removal of an
/// account (mark, remote unlink, stop and forget, or take the mark back), «Erneut versuchen», and the link hand-over.
/// </summary>
public interface ILinkedDeviceHelpers
{
    IReadOnlyList<LinkedDeviceSessionSnapshot> Snapshot();

    /// <summary>
    /// Checks the helper of every network: binary verification, then a probe that reads only its <c>hello</c> and sends
    /// <c>shutdown</c> (no <c>start</c>, so it never gets a key). A <c>hello</c> that was read is kept per network and checksum; a probe
    /// that read none (no answer in time, a start that failed) is not kept, so the next call probes again. The probe is bounded by its
    /// own limit, not by <paramref name="cancellationToken"/>.
    /// </summary>
    Task<IReadOnlyList<LinkedDeviceHelperInfo>> ListHelpersAsync(CancellationToken cancellationToken);

    /// <summary>
    /// The connection test of an account that needs no new link: from the supervisor's state, or the helper's answer to <c>status</c>,
    /// and for a WhatsApp helper that is not connected a test drain of at most <c>TestDrainMaxSeconds</c>. Takes no account lock.
    /// </summary>
    Task<SourceConnectionTestResult> TestAsync(Guid accountId, HelperNetwork network, CancellationToken cancellationToken);

    /// <summary>
    /// Marks the account (of <paramref name="network"/>) as being removed: from now on every new line of its helper is refused as
    /// "account gone" at once, a linked helper is not adopted (it is unlinked instead), and the supervisor neither starts nor restarts
    /// its helper.
    /// </summary>
    void BeginRemoval(Guid accountId, HelperNetwork network);

    /// <summary>
    /// Takes the removal mark back after a removal that failed before the rows were gone: the account's helper may start again.
    /// </summary>
    void EndRemoval(Guid accountId);

    /// <summary>
    /// Whether the account carries the removal mark of <see cref="BeginRemoval"/> (a re-link of it is refused).
    /// </summary>
    bool IsBeingRemoved(Guid accountId);

    /// <summary>
    /// Ends the device at the network (the only write besides the link, design D12), for the owner's delete only: the answer a refused
    /// adoption got during this removal, else the running helper's <c>unlink</c>, else a helper started for that purpose. Done only when
    /// the helper confirmed it within <c>UnlinkTimeoutSeconds</c>.
    /// </summary>
    Task<RemoteLogoutResult> UnlinkAsync(Guid accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Stops the account's helper, forgets it and deletes all its store folders (a folder that cannot be deleted is logged).
    /// </summary>
    Task StopAndForgetAsync(Guid accountId);

    /// <summary>
    /// Lets a helper whose restarts were stopped (crash limit, rejected binary, a terminal state other than "unlinked") start again at
    /// the next tick («Erneut versuchen»). An account being removed is unknown here.
    /// </summary>
    RestartHelperResult Restart(Guid accountId);

    /// <summary>
    /// After the helper program of <paramref name="network"/> was replaced: a helper whose restarts were stopped may start again, and a
    /// running one is ended at the next tick and started again at once, so every account of that network uses the new program.
    /// </summary>
    void UseNewBinary(HelperNetwork network);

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
    /// new. When the account is being removed or was removed meanwhile, the new device is unlinked and the helper ended (the answer is
    /// kept for the removal); when Distill is stopping, the helper is only ended.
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
