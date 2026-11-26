// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// Tokens from Microsoft's token endpoint. The access token is only ever held in memory. A class, not a record, so that its text
/// form never shows a token.
/// </summary>
/// <param name="accessToken">Short-lived token for the IMAP login (XOAUTH2)</param>
/// <param name="refreshToken">Long-lived token to obtain the next access token, or null when Microsoft sent none</param>
/// <param name="expiresInSeconds">Lifetime of the access token from <c>expires_in</c>, or null when Microsoft sent none (then the
/// token is used once and not cached)</param>
public sealed class MicrosoftTokens(string accessToken, string? refreshToken, int? expiresInSeconds = null)
{
    public string AccessToken { get; } = accessToken;

    public string? RefreshToken { get; } = refreshToken;

    public int? ExpiresInSeconds { get; } = expiresInSeconds;
}
