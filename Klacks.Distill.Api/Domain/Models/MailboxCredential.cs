// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Distill.Api.Domain.Models;

/// <summary>
/// What the IMAP login of one account uses: a password, or an OAuth2 access token for SASL XOAUTH2. The reader and the connection
/// test do not know where it came from. <see cref="None"/> is the empty credential of an account that holds no secret (Hacker News); <see cref="IsNone"/> tells it apart.
/// A class, not a record, so that its text form never shows the secret.
/// </summary>
public sealed class MailboxCredential
{
    private MailboxCredential(string secret, bool isAccessToken, bool isNone = false)
    {
        Secret = secret;
        IsAccessToken = isAccessToken;
        IsNone = isNone;
    }

    public string Secret { get; }

    public bool IsAccessToken { get; }

    public bool IsNone { get; }

    public static MailboxCredential Password(string password) => new(password, false);

    public static MailboxCredential AccessToken(string accessToken) => new(accessToken, true);

    public static MailboxCredential None() => new(string.Empty, false, true);
}
