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
    private IChatSourceKindReader _slack = null!;
    private IChatSourceKindReader _telegram = null!;
    private IChatSourceKindReader _mastodon = null!;
    private ChatSourceReaderRouter? _router;

    [SetUp]
    public void SetUp()
    {
        _slack = Reader(SourceKind.Slack);
        _telegram = Reader(SourceKind.Telegram);
        _mastodon = Reader(SourceKind.Mastodon);
        _router = null;
    }

    [TestCase(SourceKind.Slack, SourceAuthKind.SlackUserToken)]
    [TestCase(SourceKind.Telegram, SourceAuthKind.TelegramSession)]
    [TestCase(SourceKind.Mastodon, SourceAuthKind.MastodonToken)]
    public async Task Each_kind_goes_to_its_reader(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };
        var router = new ChatSourceReaderRouter([_mastodon, _slack, _telegram]);

        await router.FetchNewAsync(account, MailboxCredential.AccessToken("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None);

        foreach (var reader in new[] { _slack, _telegram, _mastodon })
        {
            await reader.Received(reader.Kind == kind ? 1 : 0).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
                Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        }
    }

    [Test]
    public async Task A_discourse_account_goes_to_the_discourse_reader()
    {
        var account = new SourceAccount { Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey };
        var discourse = Reader(SourceKind.Discourse);
        var router = new ChatSourceReaderRouter([_mastodon, _slack, _telegram, discourse]);

        await router.FetchNewAsync(account, MailboxCredential.AccessToken("x"), SourceProcessingMode.Distill, [], Empty(), Empty(), CancellationToken.None);
        await router.FetchStoredAsync(account, MailboxCredential.AccessToken("x"), new MessageRef(), Empty(), CancellationToken.None);

        await discourse.Received(1).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await discourse.Received(1).FetchStoredAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(),
            Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await NoFetchAsync(_mastodon);
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
    }

    [Test]
    public async Task A_misskey_account_goes_to_the_misskey_reader()
    {
        var account = new SourceAccount { Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken };
        var misskey = Reader(SourceKind.Misskey);
        var router = new ChatSourceReaderRouter([_mastodon, _slack, _telegram, Reader(SourceKind.Discourse), misskey]);

        await router.FetchNewAsync(account, MailboxCredential.AccessToken("x"), SourceProcessingMode.Distill, [], Empty(), Empty(), CancellationToken.None);
        await router.FetchStoredAsync(account, MailboxCredential.AccessToken("x"), new MessageRef(), Empty(), CancellationToken.None);

        await misskey.Received(1).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await misskey.Received(1).FetchStoredAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(),
            Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await NoFetchAsync(_mastodon);
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
    }

    [Test]
    public void Two_readers_of_one_kind_throw_at_construction() =>
        Should.Throw<ArgumentException>(() => new ChatSourceReaderRouter([_slack, _telegram, Reader(SourceKind.Slack)]));

    [TestCase(SourceKind.WhatsApp, SourceAuthKind.LinkedDevice)]
    [TestCase(SourceKind.Signal, SourceAuthKind.LinkedDevice)]
    [TestCase(SourceKind.Imap, SourceAuthKind.Password)]
    [TestCase(SourceKind.Imap, SourceAuthKind.MicrosoftOAuth)]
    public async Task A_linked_device_or_mail_account_reaches_no_reader(SourceKind kind, SourceAuthKind authKind)
    {
        var account = new SourceAccount { Kind = kind, AuthKind = authKind };
        var own = Reader(kind);
        var router = new ChatSourceReaderRouter([_slack, _telegram, _mastodon, own]);

        await Should.ThrowAsync<InvalidOperationException>(() => router.FetchNewAsync(
            account, MailboxCredential.Password("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None));
        await Should.ThrowAsync<InvalidOperationException>(() => router.FetchStoredAsync(
            account, MailboxCredential.Password("x"), new MessageRef(), Empty(), CancellationToken.None));
        await NoFetchAsync(own);
    }

    [Test]
    public async Task A_kind_without_a_reader_throws()
    {
        var account = new SourceAccount { Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken };
        var router = new ChatSourceReaderRouter([_slack, _telegram]);

        await Should.ThrowAsync<InvalidOperationException>(() => router.FetchNewAsync(
            account, MailboxCredential.AccessToken("x"), SourceProcessingMode.NotifyOnly, [], Empty(), Empty(), CancellationToken.None));
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
        await NoFetchAsync(_mastodon);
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
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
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
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
        await NoFetchAsync(_mastodon);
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
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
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
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
    }

    [Test]
    public async Task A_hacker_news_account_goes_to_the_hacker_news_reader()
    {
        var hackerNews = Reader(SourceKind.HackerNews);
        var account = new SourceAccount { Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile };
        var router = new ChatSourceReaderRouter([_slack, _telegram, _mastodon, hackerNews]);

        await router.FetchNewAsync(account, MailboxCredential.None(), SourceProcessingMode.Distill, [], Empty(), Empty(), CancellationToken.None);
        await router.FetchStoredAsync(account, MailboxCredential.None(), new MessageRef(), Empty(), CancellationToken.None);

        await hackerNews.Received(1).FetchNewAsync(account, Arg.Any<MailboxCredential>(), Arg.Any<SourceProcessingMode>(),
            Arg.Any<IReadOnlyList<ChatCursor>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await hackerNews.Received(1).FetchStoredAsync(
            account, Arg.Any<MailboxCredential>(), Arg.Any<MessageRef>(), Arg.Any<IReadOnlySet<string>>(), Arg.Any<CancellationToken>());
        await NoFetchAsync(_slack);
        await NoFetchAsync(_telegram);
        await NoFetchAsync(_mastodon);
    }

    private ChatSourceReaderRouter Router() => _router ??= new ChatSourceReaderRouter([_slack, _telegram, _mastodon]);

    private static async Task NoFetchAsync(IChatSourceKindReader reader)
    {
        await reader.DidNotReceiveWithAnyArgs().FetchNewAsync(default!, default!, default, default!, default!, default!, default);
        await reader.DidNotReceiveWithAnyArgs().FetchStoredAsync(default!, default!, default!, default!, default);
    }

    private static IChatSourceKindReader Reader(SourceKind kind)
    {
        var reader = Substitute.For<IChatSourceKindReader>();
        reader.Kind.Returns(kind);
        return reader;
    }

    private static IReadOnlySet<string> Empty() => new HashSet<string>(StringComparer.Ordinal);
}
