// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Infrastructure.Network;

/// <summary>
/// Thrown by <see cref="ReadOnlyHttpAllowList"/> before anything is sent, when a request is not an allowed read. The message is fixed
/// text and never names the path.
/// </summary>
public sealed class ReadOnlyRequestRefusedException() : InvalidOperationException(RefusedMessage)
{
    private const string RefusedMessage = "The request is not on the read-only allow-list.";
}
