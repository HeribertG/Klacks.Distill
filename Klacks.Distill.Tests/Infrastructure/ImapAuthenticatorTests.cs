// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text;
using Klacks.Distill.Api.Domain.Exceptions;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Mail;
using MailKit.Security;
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
    private const string ServerReply = "server-reply-marker-9b8a";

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

    [Test]
    public async Task A_rejected_access_token_becomes_a_login_rejection_without_the_server_reply()
    {
        var rejection = await Should.ThrowAsync<MailboxLoginRejectedException>(() => ImapAuthenticator.LoginAsync(
            MailboxCredential.AccessToken(AccessToken), () => throw new AuthenticationException(ServerReply)));

        rejection.ToString().ShouldNotContain(ServerReply);
        rejection.ToString().ShouldNotContain(AccessToken);
        rejection.InnerException.ShouldBeNull();
    }

    [Test]
    public async Task A_rejected_password_keeps_its_original_exception()
    {
        await Should.ThrowAsync<AuthenticationException>(() => ImapAuthenticator.LoginAsync(
            MailboxCredential.Password(Password), () => throw new AuthenticationException(ServerReply)));
    }

    [Test]
    public void Only_the_empty_credential_of_an_account_without_a_secret_is_none()
    {
        MailboxCredential.None().IsNone.ShouldBeTrue();
        MailboxCredential.None().Secret.ShouldBeEmpty();
        MailboxCredential.Password(Password).IsNone.ShouldBeFalse();
        MailboxCredential.AccessToken(AccessToken).IsNone.ShouldBeFalse();
    }

    [TestCase("none")]
    [TestCase("empty-password")]
    [TestCase("empty-token")]
    public async Task A_credential_without_a_secret_is_refused_before_any_login(string shape)
    {
        var credential = shape switch
        {
            "none" => MailboxCredential.None(),
            "empty-password" => MailboxCredential.Password(string.Empty),
            _ => MailboxCredential.AccessToken(string.Empty),
        };
        var loginCalls = 0;

        await Should.ThrowAsync<AuthenticationException>(() => ImapAuthenticator.LoginAsync(
            credential, () => { loginCalls++; return Task.CompletedTask; }));

        loginCalls.ShouldBe(0);
    }

    [Test]
    public async Task Any_other_failure_of_a_token_login_is_not_a_rejection()
    {
        await Should.ThrowAsync<IOException>(() => ImapAuthenticator.LoginAsync(
            MailboxCredential.AccessToken(AccessToken), () => throw new IOException(ServerReply)));
    }
}
