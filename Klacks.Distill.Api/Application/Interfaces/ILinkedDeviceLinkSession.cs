// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// A helper that is linking: cancel the link, log the new device out again (the single network write, design D12), or end the
/// helper. After the supervisor adopted it, it belongs to the supervisor and is not disposed by the caller.
/// </summary>
public interface ILinkedDeviceLinkSession : IAsyncDisposable
{
    Task CancelAsync();

    Task<bool?> UnlinkAsync(CancellationToken cancellationToken);
}
