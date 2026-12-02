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
/// A Discourse account gets its decrypted user API key as the credential through the chat path of the resolver, without asking
/// Microsoft. No code is Discourse-specific; this test pins that the key is decrypted like every other chat secret.
/// </summary>
[TestFixture]
public class DiscourseCredentialResolverTests
{
    private const string Key = "0123456789abcdef0123456789abcdef";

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
    public async Task The_decrypted_key_is_the_credential()
    {
        var resolution = await CreateResolver().ResolveAsync(Discourse(_protector.Protect(Key)), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.Resolved);
        resolution.Credential!.Secret.ShouldBe(Key);
        resolution.Credential.IsAccessToken.ShouldBeTrue();
        await _tokenClient.DidNotReceiveWithAnyArgs().RefreshAsync(default!, default);
    }

    [Test]
    public async Task A_flagged_account_needs_sign_in()
    {
        var account = Discourse(_protector.Protect(Key));
        account.NeedsSignIn = true;

        var resolution = await CreateResolver().ResolveAsync(account, CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
    }

    [Test]
    public async Task An_undecryptable_secret_needs_sign_in()
    {
        var resolution = await CreateResolver().ResolveAsync(Discourse("not-a-protected-value"), CancellationToken.None);

        resolution.Status.ShouldBe(MailboxCredentialStatus.SignInRequired);
        resolution.Credential.ShouldBeNull();
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
        string.Join("\n", _logs.AllText).ShouldNotContain(Key);
    }

    private MailboxCredentialResolver CreateResolver() => new(
        _accounts,
        _protector,
        _tokenClient,
        new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
        Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
        new CapturingLogger<MailboxCredentialResolver>(_logs));

    private static SourceAccount Discourse(string protectedSecret) => new()
    {
        Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, ProtectedSecret = protectedSecret,
        IsEnabled = true,
    };
}
