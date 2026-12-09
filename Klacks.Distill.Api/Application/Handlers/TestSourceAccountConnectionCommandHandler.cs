// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Mediator;

namespace Klacks.Distill.Api.Application.Handlers;

/// <summary>
/// Tests the connection of a stored account with its stored credentials and reports the kind of result, without running a pass.
/// A stored password that can no longer be decrypted is reported as a failed test, without detail. A Microsoft account that needs a
/// new sign-in, a Microsoft sign-in that is not configured and an unreachable Microsoft sign-in service each get their own kind; then
/// no mailbox is contacted. When the mail server refuses an access token, the token is dropped and the test runs exactly once more
/// with a new one. A mailbox with a password is guarded by the sign-in halt (<see cref="SignInHaltLedger"/>): the third rejected
/// password in a row answers <see cref="SourceConnectionTestKind.SignInHalted"/>, and from then on every test answers it before a
/// credential is resolved or the provider is contacted, until the owner released one more try; a connected test forgets the
/// rejections, any other failure and a test without an answer count nothing.
/// A Slack account is never handed to the mail tester: its stored token is checked at Slack (identity and scope probes); a refused
/// token marks the account as needing a new token, exactly as a pass would; a token of another workspace or Slack user is Failed;
/// Connected carries no message count. A Telegram account is never handed to the mail tester: one read of its own user under its
/// session lock (<see cref="TelegramAccountSession"/>). A WhatsApp or Signal account is never handed to the mail tester: the helper
/// supervisor answers (<see cref="LinkedDeviceAccountSession"/>). A Mastodon account is never handed to the mail tester: its stored
/// token is checked at the stored instance host (identity, scope and notification probes); a refused token marks the account as
/// needing a new token, exactly as a pass would; a token of another account id is Failed; Connected carries no message count. A Hacker
/// News account is never handed to the mail tester or the credential resolver: one user request for its stored user name (Connected
/// without a count, HackerNewsUserNotFound when the API does not know it, Failed otherwise); it never needs a new sign-in. A Discourse
/// account is never handed to the mail tester: one identity request with its stored key at its stored forum host (Connected without a
/// count when the forum user id is the stored one, Failed for another user, SignInRequired and the account marked as needing a new key
/// when the forum refuses the key, DiscourseRateLimited when it rate limits). A Misskey account is never handed to the mail tester: its
/// stored token is probed at its stored host with one notification request (never marking anything read), and only when that works
/// with one chat history request (Connected without a count when both work, MisskeyChatUnavailable when only the notification part
/// works, SignInRequired and the account marked as needing a new token when the server refuses the token, MisskeyRateLimited when it
/// rate limits, Failed for a token without the permission or any other failure). A pair
/// of kind and sign-in kind that <see cref="SourceAccountKinds"/> does not know answers Failed without contacting anything.
/// </summary>
/// <param name="repository">Finds the account</param>
/// <param name="credentials">Produces the login credential (password or access token)</param>
/// <param name="tester">Connects to the mailbox</param>
/// <param name="verifier">Checks the token of a Slack account at Slack</param>
/// <param name="telegram">Tests a Telegram account's stored session</param>
/// <param name="linkedDevices">Tests a WhatsApp or Signal account through its helper</param>
/// <param name="mastodonVerifier">Checks the token of a Mastodon account at its instance</param>
/// <param name="hackerNewsLookup">Checks the user name of a Hacker News account at the public API</param>
/// <param name="discourseLookup">Checks the key of a Discourse account at its forum</param>
/// <param name="misskeyProbe">Probes the token of a Misskey account at its server</param>
/// <param name="halts">Counts the rejected passwords per mailbox and holds the sign-in halt</param>
public sealed class TestSourceAccountConnectionCommandHandler(
    ISourceAccountRepository repository,
    IMailboxCredentialResolver credentials,
    ISourceConnectionTester tester,
    ISlackTokenVerifier verifier,
    TelegramAccountSession telegram,
    LinkedDeviceAccountSession linkedDevices,
    IMastodonTokenVerifier mastodonVerifier,
    IHackerNewsUserLookup hackerNewsLookup,
    IDiscourseIdentityLookup discourseLookup,
    IMisskeyTokenProbe misskeyProbe,
    SignInHaltLedger halts)
    : IRequestHandler<TestSourceAccountConnectionCommand, SourceConnectionTestResult?>
{
    public async Task<SourceConnectionTestResult?> Handle(
        TestSourceAccountConnectionCommand request, CancellationToken cancellationToken)
    {
        var account = await repository.FindAsync(request.AccountId, cancellationToken);
        if (account is null)
        {
            return null;
        }

        if (SourceAccountKinds.IsSlack(account))
        {
            return await TestSlackAsync(account, cancellationToken);
        }

        if (SourceAccountKinds.IsMastodon(account))
        {
            return await TestMastodonAsync(account, cancellationToken);
        }

        if (SourceAccountKinds.IsHackerNews(account))
        {
            return await TestHackerNewsAsync(account, cancellationToken);
        }

        if (SourceAccountKinds.IsDiscourse(account))
        {
            return await TestDiscourseAsync(account, cancellationToken);
        }

        if (SourceAccountKinds.IsMisskey(account))
        {
            return await TestMisskeyAsync(account, cancellationToken);
        }

        if (SourceAccountKinds.IsTelegram(account))
        {
            return await telegram.TestAsync(account.Id, cancellationToken);
        }

        if (SourceAccountKinds.IsLinkedDevice(account))
        {
            return await linkedDevices.TestAsync(account.Id, cancellationToken);
        }

        if (!SourceAccountKinds.IsMailbox(account))
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }

        var haltKey = account.AuthKind == SourceAuthKind.Password ? SignInHaltLedger.KeyOf(account.UserName, account.Host) : null;
        if (haltKey is not null && !halts.MayTry(haltKey))
        {
            return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInHalted);
        }

        var result = await TestMailboxAsync(account, cancellationToken);
        return haltKey is null ? result : Counted(haltKey, result);
    }

    private SourceConnectionTestResult Counted(string haltKey, SourceConnectionTestResult result)
    {
        if (result.Kind == SourceConnectionTestKind.Connected)
        {
            halts.Succeeded(haltKey);
            return result;
        }

        if (result.Kind != SourceConnectionTestKind.AuthenticationFailed)
        {
            return result;
        }

        return halts.Rejected(haltKey) == SignInRejectionOutcome.Halted
            ? SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInHalted)
            : result;
    }

    private async Task<SourceConnectionTestResult> TestMailboxAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var result = await tester.TestAsync(account, credential, cancellationToken);
        if (!IsRejectedAccessToken(result, credential))
        {
            return result;
        }

        credentials.DiscardRejectedAccessToken(account.Id);
        var renewed = await credentials.ResolveAsync(account, cancellationToken);
        if (renewed.Credential is not { } renewedCredential)
        {
            return Unresolved(renewed);
        }

        result = await tester.TestAsync(account, renewedCredential, cancellationToken);
        if (IsRejectedAccessToken(result, renewedCredential))
        {
            credentials.DiscardRejectedAccessToken(account.Id);
        }

        return result;
    }

    private async Task<SourceConnectionTestResult> TestSlackAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var check = await verifier.VerifyAsync(account.Id, credential.Secret, cancellationToken);
        switch (check.Kind)
        {
            case SlackTokenCheckKind.Valid
                when check.Identity is { } identity
                    && !string.IsNullOrWhiteSpace(account.ExternalTeamId)
                    && !string.IsNullOrWhiteSpace(account.ExternalUserId)
                    && string.Equals(identity.TeamId, account.ExternalTeamId, StringComparison.Ordinal)
                    && string.Equals(identity.UserId, account.ExternalUserId, StringComparison.Ordinal):
                return SourceConnectionTestResult.ConnectedWithoutCount();
            case SlackTokenCheckKind.Refused:
                await repository.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, cancellationToken);
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
            case SlackTokenCheckKind.MissingScopes:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SlackMissingScope);
            case SlackTokenCheckKind.RateLimited:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SlackRateLimited);
            default:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }
    }

    private async Task<SourceConnectionTestResult> TestMastodonAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var check = await mastodonVerifier.VerifyAsync(account.Id, account.Host, credential.Secret, cancellationToken);
        switch (check.Kind)
        {
            case MastodonTokenCheckKind.Valid
                when check.Identity is { } identity
                    && !string.IsNullOrWhiteSpace(account.ExternalUserId)
                    && string.Equals(identity.AccountId, account.ExternalUserId, StringComparison.Ordinal):
                return SourceConnectionTestResult.ConnectedWithoutCount();
            case MastodonTokenCheckKind.Refused:
                await repository.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, cancellationToken);
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
            case MastodonTokenCheckKind.MissingScopes:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.MastodonMissingScope);
            case MastodonTokenCheckKind.RateLimited:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.MastodonRateLimited);
            default:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }
    }

    private async Task<SourceConnectionTestResult> TestDiscourseAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var check = await discourseLookup.CheckAsync(account.Id, account.Host, credential.Secret, cancellationToken);
        switch (check.Kind)
        {
            case DiscourseIdentityCheckKind.Found
                when check.Identity is { } identity
                    && !string.IsNullOrWhiteSpace(account.ExternalUserId)
                    && string.Equals(identity.UserId, account.ExternalUserId, StringComparison.Ordinal):
                return SourceConnectionTestResult.ConnectedWithoutCount();
            case DiscourseIdentityCheckKind.KeyRefused:
                await repository.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, cancellationToken);
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
            case DiscourseIdentityCheckKind.RateLimited:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.DiscourseRateLimited);
            default:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }
    }

    private async Task<SourceConnectionTestResult> TestMisskeyAsync(SourceAccount account, CancellationToken cancellationToken)
    {
        var resolution = await credentials.ResolveAsync(account, cancellationToken);
        if (resolution.Credential is not { } credential)
        {
            return Unresolved(resolution);
        }

        var probe = await misskeyProbe.ProbeAsync(account.Id, account.Host, credential.Secret, cancellationToken);
        switch (probe.Result)
        {
            case MisskeyTokenProbeResult.Ok:
                return await misskeyProbe.ChatProbeAsync(account.Id, account.Host, credential.Secret, cancellationToken)
                    ? SourceConnectionTestResult.ConnectedWithoutCount()
                    : SourceConnectionTestResult.Failure(SourceConnectionTestKind.MisskeyChatUnavailable);
            case MisskeyTokenProbeResult.Refused:
                await repository.MarkNeedsSignInAsync(account.Id, account.ProtectedSecret, cancellationToken);
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.SignInRequired);
            case MisskeyTokenProbeResult.RateLimited:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.MisskeyRateLimited);
            default:
                return SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed);
        }
    }

    private async Task<SourceConnectionTestResult> TestHackerNewsAsync(SourceAccount account, CancellationToken cancellationToken) =>
        await hackerNewsLookup.CheckAsync(account.Id, account.ExternalUserId ?? string.Empty, cancellationToken) switch
        {
            HackerNewsUserCheckKind.Found => SourceConnectionTestResult.ConnectedWithoutCount(),
            HackerNewsUserCheckKind.NotFound => SourceConnectionTestResult.Failure(SourceConnectionTestKind.HackerNewsUserNotFound),
            _ => SourceConnectionTestResult.Failure(SourceConnectionTestKind.Failed),
        };

    private static bool IsRejectedAccessToken(SourceConnectionTestResult result, MailboxCredential credential) =>
        credential.IsAccessToken && result.Kind == SourceConnectionTestKind.AuthenticationFailed;

    private static SourceConnectionTestResult Unresolved(MailboxCredentialResolution resolution) =>
        SourceConnectionTestResult.Failure(resolution.Status switch
        {
            MailboxCredentialStatus.SignInRequired => SourceConnectionTestKind.SignInRequired,
            MailboxCredentialStatus.SignInNotConfigured => SourceConnectionTestKind.SignInNotConfigured,
            MailboxCredentialStatus.SignInServiceUnreachable => SourceConnectionTestKind.SignInServiceUnreachable,
            MailboxCredentialStatus.SignInAppRejected => SourceConnectionTestKind.SignInAppRejected,
            _ => SourceConnectionTestKind.Failed,
        });
}
