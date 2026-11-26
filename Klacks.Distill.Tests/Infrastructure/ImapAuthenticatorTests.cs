// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The XOAUTH2 initial response can be checked without a server. Whether the connector really picks XOAUTH2 for an access token
/// and plain login for a password can only be seen against a real IMAP server with TLS; that is part of the supervised Task 8.
/// </summary>
[TestFixture]
public class ImapAuthenticatorTests
{
    private const string UserName = "someone@outlook.com";
    private const string AccessToken = "access-token-marker-2c3d";
    private const string Password = "mailbox-secret-5d41402a";

    [Test]
    public void The_oauth2_mechanism_is_xoauth2_and_sends_user_and_bearer_token_in_the_documented_format()
    {
        var mechanism = ImapAuthenticator.CreateOAuth2Mechanism(UserName, AccessToken);

        var initialResponse = mechanism.Challenge(null!, CancellationToken.None);

        mechanism.MechanismName.ShouldBe("XOAUTH2");
        Encoding.UTF8.GetString(Convert.FromBase64String(initialResponse))
            .ShouldBe($"user={UserName}\u0001auth=Bearer {AccessToken}\u0001\u0001");
    }

    [Test]
    public void A_credential_says_what_it_is_and_never_shows_its_secret_as_text()
    {
        var token = MailboxCredential.AccessToken(AccessToken);
        var password = MailboxCredential.Password(Password);

        token.IsAccessToken.ShouldBeTrue();
        token.Secret.ShouldBe(AccessToken);
        password.IsAccessToken.ShouldBeFalse();
        password.Secret.ShouldBe(Password);
        token.ToString().ShouldNotContain(AccessToken);
        password.ToString().ShouldNotContain(Password);
    }
}
