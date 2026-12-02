// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using MailKit.Net.Imap;
using MailKit.Security;

namespace Klacks.Distill.Api.Infrastructure.Mail;

/// <summary>
/// Logs an IMAP client in with the credential of the account: SASL XOAUTH2 for an access token, user name and password otherwise.
/// An access token is never offered as a password. A refused access token becomes a <see cref="MailboxLoginRejectedException"/>,
/// so the caller can replace the token once; a refused password keeps the original exception. A credential without a secret
/// (<see cref="MailboxCredential.None"/> or an empty one) is refused with an <see cref="AuthenticationException"/> before any login.
/// </summary>
internal static class ImapAuthenticator
{
    private const string NoSecretMessage = "The credential holds no secret; no login was attempted.";

    internal static Task AuthenticateAsync(
        ImapClient client, string userName, MailboxCredential credential, CancellationToken cancellationToken) =>
        LoginAsync(credential, () => credential.IsAccessToken
            ? client.AuthenticateAsync(CreateOAuth2Mechanism(userName, credential.Secret), cancellationToken)
            : client.AuthenticateAsync(userName, credential.Secret, cancellationToken));

    internal static SaslMechanismOAuth2 CreateOAuth2Mechanism(string userName, string accessToken) => new(userName, accessToken);

    internal static async Task LoginAsync(MailboxCredential credential, Func<Task> login)
    {
        if (credential.IsNone || string.IsNullOrEmpty(credential.Secret))
        {
            throw new AuthenticationException(NoSecretMessage);
        }

        try
        {
            await login();
        }
        catch (AuthenticationException) when (credential.IsAccessToken)
        {
            throw new MailboxLoginRejectedException();
        }
    }
}
