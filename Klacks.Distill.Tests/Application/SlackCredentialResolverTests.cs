// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// A Slack account gets its decrypted user token as the credential, on a PC without any Microsoft configuration and without asking
/// Microsoft. The Slack branch comes before the password and Microsoft branches; a row whose kind and sign-in kind disagree about
/// Slack gets no credential at all, so a Slack token never reaches the mail login and a stored secret never reaches Microsoft.
/// </summary>
[TestFixture]
public class SlackCredentialResolverTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string ConfiguredClientId = "11111111-2222-3333-4444-555555555555";

    private ISourceAccountRepository _accounts = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private DataProtectionSecretProtector _protector = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _logs = new LogCapture();
    }

    [Test]
    public async Task A_slack_account_gets_its_token_without_microsoft_configuration()
    {
        var resolution = await CreateResolver().ResolveAsync(Slack(_protector.Protect(Token)), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(Token);
        resolution.Credential.IsAccessToken.ShouldBeTrue();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_slack_account_that_needs_a_new_token_is_not_read()
    {
        var account = Slack(_protector.Protect(Token));
        account.NeedsSignIn = true;

        (await CreateResolver().ResolveAsync(account, CancellationToken.None)).Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
    }

    [Test]
    public async Task An_undecryptable_token_asks_for_a_new_one_without_setting_the_flag()
    {
        var resolution = await CreateResolver().ResolveAsync(Slack("not-a-protected-value"), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        string.Join("\n", _logs.AllText).ShouldNotContain(Token);
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.MicrosoftOAuth)]
    [TestCase(SourceKind.Slack, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.SlackUserToken)]
    public async Task A_row_whose_kind_and_sign_in_kind_disagree_about_slack_gets_no_credential_and_microsoft_is_never_asked(
        SourceKind kind, SourceAuthKind authKind)
    {
        var account = Slack(_protector.Protect(Token));
        account.Kind = kind;
        account.AuthKind = authKind;

        var resolution = await CreateResolver(ConfiguredClientId).ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Unreadable);
        resolution.Credential.ShouldBeNull();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
        await _accounts.DidNotReceiveWithAnyArgs().FindAsync(default, default);
    }

    private MailboxCredentialResolver CreateResolver(string clientId = "") => new(
        _accounts,
        _protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = clientId }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private static SourceAccount Slack(string protectedSecret) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, ProtectedSecret = protectedSecret,
        IsEnabled = true,
    };
}
