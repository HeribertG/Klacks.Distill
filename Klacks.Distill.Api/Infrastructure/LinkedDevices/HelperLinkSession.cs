// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;

namespace Klacks.Distill.Api.Infrastructure.LinkedDevices;

/// <summary>
/// A linking helper as the link flow sees it; the supervisor reads <see cref="Session"/>, <see cref="Observer"/> and
/// <see cref="Handler"/> when it adopts it.
/// </summary>
/// <param name="session">The running helper</param>
/// <param name="observer">Its observer</param>
/// <param name="handler">Its line handler</param>
public sealed class HelperLinkSession(HelperSession session, LinkObserver observer, LinkingLineHandler handler) : ILinkedDeviceLinkSession
{
    internal HelperSession Session { get; } = session;

    internal LinkObserver Observer { get; } = observer;

    internal LinkingLineHandler Handler { get; } = handler;

    public Task CancelAsync() => Session.CancelLinkAsync();

    public Task<bool?> UnlinkAsync(CancellationToken cancellationToken) => Session.UnlinkAsync(cancellationToken);

    public ValueTask DisposeAsync() => Session.DisposeAsync();
}
