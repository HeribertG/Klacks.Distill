// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The only way Distill talks to Microsoft's identity platform: start a device code sign-in, poll it, refresh a token. Always on
/// https://login.microsoftonline.com with the configured tenant. Without a usable client id nothing is sent. A failure is a result,
/// never an exception; only a cancellation by the caller propagates. Nothing a method receives or returns is written to a log.
/// </summary>
public interface IMicrosoftTokenClient
{
    /// <returns>The codes; otherwise unavailable (not configured, no usable answer, or refused for another reason) or client
    /// rejected (Microsoft rejected the configured application)</returns>
    Task<MicrosoftDeviceCodeStart> StartDeviceCodeAsync(CancellationToken cancellationToken);

    /// <param name="deviceCode">The device code of the pending sign-in</param>
    /// <param name="cancellationToken">Cancels the request</param>
    Task<MicrosoftTokenPollResult> PollDeviceCodeAsync(string deviceCode, CancellationToken cancellationToken);

    /// <param name="refreshToken">The decrypted stored refresh token</param>
    /// <param name="cancellationToken">Cancels the request</param>
    Task<MicrosoftTokenRefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken);
}
