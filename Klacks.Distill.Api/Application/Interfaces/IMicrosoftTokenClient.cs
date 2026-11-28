// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Models;

namespace Klacks.Distill.Api.Application.Interfaces;

/// <summary>
/// The only way Distill talks to Microsoft's identity platform: start a device code sign-in (for the mailbox, or for the open links in
/// Outlook), poll it, refresh a token for the mailbox or for Microsoft Graph. Always on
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

    /// <summary>
    /// Starts the device code sign-in that asks only for <c>Mail.ReadBasic</c> of Microsoft Graph (and <c>offline_access</c>); never
    /// together with the mailbox scope, which a personal account refuses in one request.
    /// </summary>
    Task<MicrosoftDeviceCodeStart> StartOpenLinkDeviceCodeAsync(CancellationToken cancellationToken);

    /// <param name="refreshToken">The decrypted stored refresh token</param>
    /// <param name="cancellationToken">Cancels the request</param>
    /// <returns>A Graph access token for <c>Mail.ReadBasic</c>; rejected when Microsoft no longer accepts the token or the consent</returns>
    Task<MicrosoftTokenRefreshResult> RefreshForGraphAsync(string refreshToken, CancellationToken cancellationToken);
}
