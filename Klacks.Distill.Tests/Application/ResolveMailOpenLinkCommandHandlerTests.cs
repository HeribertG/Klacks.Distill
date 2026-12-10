// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Commands;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Handlers;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Graph;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

/// <summary>
/// The open link of a note is resolved at click time from stored, validated parts only: the link resolver decides whether the note
/// may offer an open action at all, Microsoft is asked only for a Microsoft mail with open links enabled and a mailbox that needs no
/// new sign-in, the lookup gate is respected, and the Graph answer is checked before it is handed on (decisions D5, D7, D12, D19,
/// D20, D24). Every refusal has its own kind.
/// </summary>
[TestFixture]
public class ResolveMailOpenLinkCommandHandlerTests
{
    private const string MessageId = "<resolve-marker@example.org>";
    private const string GraphToken = "graph-access-marker-7777";
    private const string UsedSecret = "p";
    private const string WebLink = "https://outlook.live.com/owa/?ItemID=AQMk-resolve&exvsurl=1&viewmodel=ReadMessageItem";
    private const string ClientId = "11111111-2222-3333-4444-555555555555";
    private const int RetryAfterSeconds = 99999;
    private const int MaxRetryAfterSeconds = 3600;

    private static readonly DateTimeOffset Now = new(2026, 11, 28, 8, 0, 0, TimeSpan.Zero);

    private IMessageRepository _messages = null!;
    private ISourceAccountRepository _accounts = null!;
    private IMicrosoftGraphTokenResolver _graphTokens = null!;
    private IMicrosoftGraphMailClient _graph = null!;
    private GraphLookupGate _gate = null!;
    private AdjustableTimeProvider _time = null!;
    private LogCapture _logs = null!;
    private ResolveMailOpenLinkCommandHandler _handler = null!;
    private SourceAccount _account = null!;
    private GraphTokenResolution _resolution = null!;
    private Guid _messageRefId;

    [SetUp]
    public void SetUp()
    {
        _messages = Substitute.For<IMessageRepository>();
        _accounts = Substitute.For<ISourceAccountRepository>();
        _graphTokens = Substitute.For<IMicrosoftGraphTokenResolver>();
        _graph = Substitute.For<IMicrosoftGraphMailClient>();
        _gate = new GraphLookupGate();
        _time = new AdjustableTimeProvider(Now);
        _logs = new LogCapture();
        _handler = Handler(new NoteLinkResolver([new SlackNoteLinkBuilder(), new TelegramNoteLinkBuilder(), new MailNoteLinkBuilder()]), ClientId);
        _account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.MicrosoftOAuth, Host = "outlook.office365.com",
            UserName = "me@hotmail.com", ProtectedSecret = UsedSecret, MailOpenLinkState = MailOpenLinkState.Enabled, IsEnabled = true,
        };
        _messageRefId = Guid.NewGuid();
        _resolution = GraphTokenResolution.Resolved(GraphToken, UsedSecret);
        SourceIs(MicrosoftSource(MessageId));
        _accounts.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns(_account);
        _graphTokens.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(_resolution);
        GraphAnswers(GraphWebLinkLookup.Found(WebLink));
    }

    [Test]
    public async Task A_webmail_note_answers_its_start_page_and_microsoft_is_never_asked()
    {
        SourceIs(new NoteLinkSource(SourceKind.Imap, null, "7:1", null, _account.Id, SourceAuthKind.Password, "me@gmx.net", "imap.gmx.net", MessageId));

        var outcome = await Handle();

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        outcome.LinkKind.ShouldBe(NoteOpenLinkKind.Mailbox);
        outcome.Url.ShouldBe("https://www.gmx.net/mail/");
        await NothingAskedOfMicrosoftAsync();
    }

    [TestCase(MailOpenLinkState.NotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal)]
    public async Task A_declined_microsoft_mailbox_answers_the_outlook_inbox_and_microsoft_is_never_asked(MailOpenLinkState state)
    {
        SourceIs(new NoteLinkSource(
            SourceKind.Imap, null, "7:1", null, _account.Id, SourceAuthKind.MicrosoftOAuth, "me@hotmail.com", "outlook.office365.com",
            MessageId, state, OpenLinksDeclined: true));

        var outcome = await Handle();

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        outcome.LinkKind.ShouldBe(NoteOpenLinkKind.Mailbox);
        outcome.Url.ShouldBe("https://outlook.live.com/mail/0/");
        await NothingAskedOfMicrosoftAsync();
    }

    [Test]
    public async Task A_slack_note_answers_its_permalink_through_the_same_seam_and_microsoft_is_never_asked()
    {
        SourceIs(new NoteLinkSource(SourceKind.Slack, "https://example.slack.com/", "D0CONV01:1.000001", null));

        var outcome = await Handle();

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        outcome.LinkKind.ShouldBe(NoteOpenLinkKind.Exact);
        outcome.Url.ShouldBe("https://example.slack.com/archives/D0CONV01/p1000001");
        await NothingAskedOfMicrosoftAsync();
    }

    [Test]
    public async Task A_telegram_supergroup_note_answers_its_message_link_through_the_same_seam_and_microsoft_is_never_asked()
    {
        SourceIs(new NoteLinkSource(SourceKind.Telegram, null, "s1234567890:88", null));

        var outcome = await Handle();

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        outcome.LinkKind.ShouldBe(NoteOpenLinkKind.Exact);
        outcome.Url.ShouldBe("https://t.me/c/1234567890/88");
        await NothingAskedOfMicrosoftAsync();
    }

    [Test]
    public async Task A_note_the_link_resolver_refuses_gets_no_link_and_microsoft_is_never_asked()
    {
        var refusing = Substitute.For<INoteLinkBuilder>();
        refusing.Kind.Returns(SourceKind.Imap);
        refusing.Link(Arg.Any<NoteLinkSource>()).Returns((NoteOpenLink?)null);
        var handler = Handler(new NoteLinkResolver([refusing]), ClientId);

        var outcome = await handler.Handle(new ResolveMailOpenLinkCommand(_messageRefId), CancellationToken.None);

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Refused);
        outcome.Url.ShouldBeNull();
        await NothingAskedOfMicrosoftAsync();
    }

    [Test]
    public async Task A_chat_note_without_a_link_is_not_a_mail_note()
    {
        SourceIs(new NoteLinkSource(SourceKind.Telegram, null, "g42:7", null));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.NotMailNote);
    }

    [Test]
    public async Task An_unknown_provider_has_no_link()
    {
        SourceIs(new NoteLinkSource(SourceKind.Imap, null, "7:1", null, _account.Id, SourceAuthKind.Password, "me@example.org", "imap.example.org", MessageId));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.NoOpenLink);
    }

    [Test]
    public async Task A_microsoft_mail_without_message_id_has_no_link_and_microsoft_is_not_asked()
    {
        SourceIs(MicrosoftSource(null));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.NoOpenLink);
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [TestCase(MailOpenLinkState.NotSetUp, MailOpenLinkRefusal.OpenLinksNotSetUp)]
    [TestCase(MailOpenLinkState.NeedsRenewal, MailOpenLinkRefusal.OpenLinksNeedRenewal)]
    public async Task Open_links_that_are_not_set_up_are_refused_before_microsoft(MailOpenLinkState state, MailOpenLinkRefusal expected)
    {
        SourceIs(MicrosoftSource(MessageId, state));

        (await Handle()).Refusal.ShouldBe(expected);
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [Test]
    public async Task Without_a_configured_client_id_microsoft_is_not_asked()
    {
        var handler = Handler(new NoteLinkResolver([new MailNoteLinkBuilder()]), string.Empty);

        (await handler.Handle(new ResolveMailOpenLinkCommand(_messageRefId), CancellationToken.None)).Refusal
            .ShouldBe(MailOpenLinkRefusal.MicrosoftNotConfigured);
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [Test]
    public async Task A_resolvable_note_gives_the_checked_weblink_and_logs_neither_id_nor_link_nor_token()
    {
        var outcome = await Handle();

        outcome.Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        outcome.LinkKind.ShouldBe(NoteOpenLinkKind.Exact);
        outcome.Url.ShouldBe(WebLink);
        await _graph.Received(1).FindWebLinkAsync(GraphToken, MessageId, Arg.Any<CancellationToken>());
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain("marker");
        logged.ShouldNotContain("AQMk");
        outcome.ToString().ShouldNotContain("AQMk");
    }

    [Test]
    public async Task An_unknown_note_is_not_found()
    {
        _messages.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>()).Returns([]);

        (await Handle()).Result.ShouldBe(ResolveMailOpenLinkResult.NoteNotFound);
    }

    [Test]
    public async Task An_account_gone_between_the_link_source_and_the_lookup_is_not_found()
    {
        _accounts.FindAsync(_account.Id, Arg.Any<CancellationToken>()).Returns((SourceAccount?)null);

        (await Handle()).Result.ShouldBe(ResolveMailOpenLinkResult.NoteNotFound);
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [Test]
    public async Task A_mailbox_that_needs_a_new_sign_in_is_refused_before_microsoft()
    {
        _account.NeedsSignIn = true;

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.MailboxNeedsSignIn);
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
    }

    [TestCase(GraphTokenStatus.NeedsRenewal, MailOpenLinkRefusal.OpenLinksNeedRenewal)]
    [TestCase(GraphTokenStatus.SignInRequired, MailOpenLinkRefusal.MailboxNeedsSignIn)]
    [TestCase(GraphTokenStatus.NotConfigured, MailOpenLinkRefusal.MicrosoftNotConfigured)]
    [TestCase(GraphTokenStatus.Unavailable, MailOpenLinkRefusal.MicrosoftUnavailable)]
    [TestCase(GraphTokenStatus.AppRejected, MailOpenLinkRefusal.MicrosoftAppRejected)]
    public async Task Without_a_graph_token_graph_is_not_asked(GraphTokenStatus status, MailOpenLinkRefusal expected)
    {
        _graphTokens.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(GraphTokenResolution.Unresolved(status));

        (await Handle()).Refusal.ShouldBe(expected);
        await _graph.DidNotReceiveWithAnyArgs().FindWebLinkAsync(default!, default!, default);
    }

    [Test]
    public async Task A_rejected_graph_refresh_needs_renewal()
    {
        _graphTokens.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(GraphTokenResolution.Unresolved(GraphTokenStatus.NeedsRenewal));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.OpenLinksNeedRenewal);
    }

    [Test]
    public async Task No_mail_with_this_id_is_gone()
    {
        GraphAnswers(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.NotFound));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.MessageGone);
    }

    [Test]
    public async Task Two_mails_with_this_id_are_ambiguous()
    {
        GraphAnswers(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Ambiguous));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.Ambiguous);
    }

    [Test]
    public async Task A_rate_limit_hands_on_a_capped_retry_after_and_closes_the_gate()
    {
        GraphAnswers(GraphWebLinkLookup.Limited(RetryAfterSeconds));

        var outcome = await Handle();

        outcome.Refusal.ShouldBe(MailOpenLinkRefusal.GraphThrottled);
        outcome.RetryAfterSeconds.ShouldBe(MaxRetryAfterSeconds);
        _gate.ClosedForSeconds(_account.Id, Now.UtcDateTime).ShouldBe(MaxRetryAfterSeconds);
    }

    [Test]
    public async Task A_rate_limit_hands_on_a_capped_retry_after()
    {
        GraphAnswers(GraphWebLinkLookup.Limited(RetryAfterSeconds));

        (await Handle()).RetryAfterSeconds.ShouldBe(MaxRetryAfterSeconds);
    }

    [Test]
    public async Task A_closed_gate_answers_throttled_with_the_remaining_seconds_and_graph_is_not_asked()
    {
        _gate.Close(_account.Id, Now.UtcDateTime, 30);
        _time.Advance(TimeSpan.FromSeconds(10));

        var outcome = await Handle();

        outcome.Refusal.ShouldBe(MailOpenLinkRefusal.GraphThrottled);
        outcome.RetryAfterSeconds.ShouldBe(20);
        await _graph.DidNotReceiveWithAnyArgs().FindWebLinkAsync(default!, default!, default);
    }

    [Test]
    public async Task A_used_up_minute_budget_answers_throttled_and_graph_is_not_asked_again()
    {
        for (var lookup = 0; lookup < MailOpenLinkDefaults.MaxLookupsPerMinute; lookup++)
        {
            (await Handle()).Result.ShouldBe(ResolveMailOpenLinkResult.Resolved);
        }

        var outcome = await Handle();

        outcome.Refusal.ShouldBe(MailOpenLinkRefusal.GraphThrottled);
        await _graph.Received(MailOpenLinkDefaults.MaxLookupsPerMinute).FindWebLinkAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_minute_budget_counts_attempts_so_failing_refreshes_do_not_reach_the_token_resolver_after_the_limit()
    {
        _graphTokens.ResolveAsync(_account, Arg.Any<CancellationToken>()).Returns(GraphTokenResolution.Unresolved(GraphTokenStatus.Unavailable));
        for (var attempt = 0; attempt < MailOpenLinkDefaults.MaxLookupsPerMinute; attempt++)
        {
            (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.MicrosoftUnavailable);
        }

        var outcome = await Handle();

        outcome.Refusal.ShouldBe(MailOpenLinkRefusal.GraphThrottled);
        outcome.RetryAfterSeconds.ShouldBe(MailOpenLinkDefaults.LookupWindowSeconds);
        await _graphTokens.Received(MailOpenLinkDefaults.MaxLookupsPerMinute).ResolveAsync(_account, Arg.Any<CancellationToken>());
        await _graph.DidNotReceiveWithAnyArgs().FindWebLinkAsync(default!, default!, default);
    }

    [Test]
    public async Task A_forbidden_answer_marks_the_open_links_for_renewal()
    {
        GraphAnswers(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Forbidden));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.OpenLinksNeedRenewal);
        await _graphTokens.Received(1).MarkNeedsRenewalAsync(_account.Id, _resolution, Arg.Any<CancellationToken>());
        await _accounts.DidNotReceiveWithAnyArgs().MarkNeedsSignInAsync(default, default!, default);
    }

    [Test]
    public async Task An_unauthorized_answer_drops_the_cached_token_and_is_unavailable()
    {
        GraphAnswers(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unauthorized));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.MicrosoftUnavailable);
        _graphTokens.Received(1).Discard(_account.Id);
    }

    [Test]
    public async Task Graph_unavailable_is_unavailable_and_changes_nothing()
    {
        GraphAnswers(GraphWebLinkLookup.Of(GraphWebLinkLookupKind.Unavailable));

        (await Handle()).Refusal.ShouldBe(MailOpenLinkRefusal.MicrosoftUnavailable);
        await _graphTokens.DidNotReceiveWithAnyArgs().MarkNeedsRenewalAsync(default, default!, default);
        _graphTokens.DidNotReceiveWithAnyArgs().Discard(default);
    }

    [TestCase("https://evil.example/owa/?ItemID=x")]
    [TestCase("javascript:alert(1)")]
    [TestCase("https://outlook.live.com/owa/?ItemID=x#y")]
    public async Task A_weblink_outside_the_allow_list_is_refused(string webLink)
    {
        GraphAnswers(GraphWebLinkLookup.Found(webLink));

        var outcome = await Handle();

        outcome.Refusal.ShouldBe(MailOpenLinkRefusal.MicrosoftAnswerRefused);
        outcome.Url.ShouldBeNull();
    }

    private ResolveMailOpenLinkCommandHandler Handler(NoteLinkResolver links, string clientId) => new(
        _messages, _accounts, links, _graphTokens, _graph, _gate, _time,
        Options.Create(new MicrosoftSignInOptions { ClientId = clientId }),
        Options.Create(new DistillOptions()),
        new CapturingLogger<ResolveMailOpenLinkCommandHandler>(_logs));

    private Task<ResolveMailOpenLinkOutcome> Handle() =>
        _handler.Handle(new ResolveMailOpenLinkCommand(_messageRefId), CancellationToken.None);

    private async Task NothingAskedOfMicrosoftAsync()
    {
        await _graphTokens.DidNotReceiveWithAnyArgs().ResolveAsync(default!, default);
        await _graph.DidNotReceiveWithAnyArgs().FindWebLinkAsync(default!, default!, default);
    }

    private NoteLinkSource MicrosoftSource(string? messageId, MailOpenLinkState state = MailOpenLinkState.Enabled) => new(
        SourceKind.Imap, null, "7:42", null, _account.Id, SourceAuthKind.MicrosoftOAuth, "me@hotmail.com", "outlook.office365.com",
        messageId, state);

    private void SourceIs(NoteLinkSource source) =>
        _messages.ListLinkSourcesAsync(Arg.Any<IReadOnlyCollection<Guid>>(), Arg.Any<CancellationToken>(), Arg.Any<DateTime?>())
            .Returns(new Dictionary<Guid, NoteLinkSource> { [_messageRefId] = source });

    private void GraphAnswers(GraphWebLinkLookup lookup) =>
        _graph.FindWebLinkAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(lookup);
}
