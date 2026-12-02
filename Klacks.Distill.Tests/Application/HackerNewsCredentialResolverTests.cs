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
/// A Hacker News account holds no secret: it resolves to the empty credential without decrypting anything, also when its sign-in flag
/// is set. Every other chat kind with an empty stored secret still needs a new sign-in, so the credential-free branch is reachable only
/// through the valid Hacker News pair.
/// </summary>
[TestFixture]
public class HackerNewsCredentialResolverTests
{
    private ISourceAccountRepository _accounts = null!;
    private IMicrosoftTokenClient _tokenClient = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _accounts = Substitute.For<ISourceAccountRepository>();
        _tokenClient = Substitute.For<IMicrosoftTokenClient>();
        _logs = new LogCapture();
    }

    [Test]
    public async Task A_hacker_news_account_resolves_without_decrypting()
    {
        var protector = Substitute.For<ISecretProtector>();

        var resolution = await CreateResolver(protector).ResolveAsync(HackerNews(), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBeEmpty();
        resolution.Credential.IsAccessToken.ShouldBeFalse();
        protector.DidNotReceiveWithAnyArgs().Unprotect(default!);
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task It_resolves_even_when_the_flag_is_set()
    {
        var account = HackerNews();
        account.NeedsSignIn = true;

        var resolution = await CreateResolver(Substitute.For<ISecretProtector>()).ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
    }

    [Test]
    public async Task An_empty_secret_of_any_other_chat_kind_still_needs_sign_in()
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        var slack = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, ProtectedSecret = string.Empty,
            IsEnabled = true,
        };

        var resolution = await CreateResolver(protector).ResolveAsync(slack, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
    }

    [TestCase(SourceAuthKind.Password)]
    [TestCase(SourceAuthKind.MastodonToken)]
    [TestCase(SourceAuthKind.SlackUserToken)]
    public async Task A_kind_7_row_with_another_auth_kind_is_unreadable(SourceAuthKind authKind)
    {
        var protector = Substitute.For<ISecretProtector>();
        var account = HackerNews();
        account.AuthKind = authKind;

        var resolution = await CreateResolver(protector).ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Unreadable);
        resolution.Credential.ShouldBeNull();
        protector.DidNotReceiveWithAnyArgs().Unprotect(default!);
    }

    private MailboxCredentialResolver CreateResolver(ISecretProtector protector) => new(
        _accounts,
        protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private static SourceAccount HackerNews() => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, ProtectedSecret = string.Empty,
        UserName = "owner", ExternalUserId = "owner", IsEnabled = true,
    };
}
