// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// No chat account is ever handed to the reader of another kind; an account whose pair is unknown reaches no reader.
/// </summary>
[TestFixture]
public class ChatSourceReaderRouterTests
{
    private IChatSourceReader _slack = null!;
    private IChatSourceReader _telegram = null!;
    private IChatSourceReader _mastodon = null!;

    [SetUp]
    public void SetUp()
    {
        _slack = Substitute.For<IChatSourceReader>();
        _telegram = Substitute.For<IChatSourceReader>();
        _mastodon = Substitute.For<IChatSourceReader>();
    }

    [Test]
    public async Task A_mastodon_account_goes_to_the_mastodon_reader()
    {
        var account = new SourceAccount { Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken };

        await Router().FetchNewAsync(account, MailboxCredential.AccessToken("x"), SourceProcessingMode.Distill, [], Empty(), Empty(), CancellationToken.None);
        await Router().FetchStoredAsync(account, MailboxCredential.AccessToken("x"), new MessageRef(), Empty(), CancellationToken.None);

        await _mastodon.Received(1).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await _mastodon.Received(1).FetchStoredAsync(
            account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        _slack.ReceivedCalls().ShouldBeEmpty();
        _telegram.ReceivedCalls().ShouldBeEmpty();
    }

    [TestCase(SourceKind.Mastodon, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.Password)]
    [TestCase(SourceKind.Slack, SourceAuthKind.MastodonToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.MastodonToken)]
    public async Task A_mismatched_pair_with_the_mastodon_kind_reaches_no_reader(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        await Should.ThrowAsync<InvalidOperationException>(() => Router().FetchNewAsync(
            account, MailboxCredential.AccessToken("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None));
        _slack.ReceivedCalls().ShouldBeEmpty();
        _telegram.ReceivedCalls().ShouldBeEmpty();
        _mastodon.ReceivedCalls().ShouldBeEmpty();
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken, true, false)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession, false, true)]
    public async Task Each_kind_goes_to_its_own_reader(SourceKind kind, SourceAuthKind authKind, bool slack, bool telegram)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        await Router().FetchNewAsync(account, MailboxCredential.AccessToken("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None);
        await Router().FetchStoredAsync(account, MailboxCredential.AccessToken("x"), new MessageRef(), Empty(), CancellationToken.None);

        await _slack.Received(slack ? 1 : 0).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await _telegram.Received(telegram ? 1 : 0).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await _slack.Received(slack ? 1 : 0).FetchStoredAsync(
            account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await _telegram.Received(telegram ? 1 : 0).FetchStoredAsync(
            account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
    }

    [TestCase(SourceKind.Telegram, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Slack, SourceAuthKind.TelegramSession)]
    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase((SourceKind)9, SourceAuthKind.TelegramSession)]
    public async Task An_unknown_pair_reaches_no_reader(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };

        await Should.ThrowAsync<InvalidOperationException>(() => Router().FetchNewAsync(
            account, MailboxCredential.AccessToken("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None));
        await Should.ThrowAsync<InvalidOperationException>(() => Router().FetchStoredAsync(
            account, MailboxCredential.AccessToken("x"), new MessageRef(), Empty(), CancellationToken.None));
        _slack.ReceivedCalls().ShouldBeEmpty();
        _telegram.ReceivedCalls().ShouldBeEmpty();
    }

    [TestCase(SourceKind.WhatsApp)]
    [TestCase(SourceKind.Signal)]
    public async Task A_linked_device_account_reaches_no_chat_reader(SourceKind kind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = SourceAuthKind.LinkedDevice };

        await Should.ThrowAsync<InvalidOperationException>(() => Router().FetchNewAsync(
            account, MailboxCredential.Password("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None));
        await Should.ThrowAsync<InvalidOperationException>(() => Router().FetchStoredAsync(
            account, MailboxCredential.Password("x"), new MessageRef(), Empty(), CancellationToken.None));
        _slack.ReceivedCalls().ShouldBeEmpty();
        _telegram.ReceivedCalls().ShouldBeEmpty();
    }

    private ChatSourceReaderRouter Router() => new(_slack, _telegram, _mastodon);

    private static IReadOnlySet<string> Empty() => new HashSet<string>(StringComparer.Ordinal);
}
