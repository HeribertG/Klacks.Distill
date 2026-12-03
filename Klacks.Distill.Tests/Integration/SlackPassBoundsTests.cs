// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Slack account's share of a pass is bounded: its reading stops at a time limit (keeping what was read, reported like a rate limit,
/// the other accounts still read) and it asks Slack for at most a fixed number of names per pass.
/// </summary>
[TestFixture]
public class SlackPassBoundsTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string FirstConversation = "D0AAAA01";
    private const string SecondConversation = "D0BBBB01";
    private const string Group = "G0GROUP1";
    private const string Channel = "C0CHAN01";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private DistillDbContext _context = null!;
    private FakeSlackHttpHandler _slack = null!;
    private FakeSourceReader _mailReader = null!;
    private FakeDistiller _distiller = null!;
    private ManualTimeProvider _time = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _mailReader = new FakeSourceReader();
        _distiller = new FakeDistiller();
        _slack = new FakeSlackHttpHandler();
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies());
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _context.SourceAccounts.AddRange(
            new SourceAccount
            {
                Id = MailAccount, Kind = SourceKind.Imap, DisplayName = "Mail", Host = "imap.test", Port = 993, UseSsl = true,
                UserName = "user", ProtectedSecret = _protector.Protect("mailbox-secret"), Folder = "INBOX", IsEnabled = true, CreatedUtc = Now,
            },
            new SourceAccount
            {
                Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
                Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
                CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = Self,
            });
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _slack.Dispose();
        await _context.DisposeAsync();
    }

    [Test]
    public async Task A_slack_account_that_runs_out_of_time_keeps_what_was_read_reports_it_and_the_pass_goes_on()
    {
        _mailReader.MessagesByAccount[MailAccount] = [new SourceMessage(
            10, $"{FakeSourceReader.UidValidity}:10", "Anna", "anna@example.org", "Subject", Now, "Body", false, MessagePlatform.Mail)];
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im(FirstConversation, Anna), SlackJson.Im(SecondConversation, Bob)));
        _slack.On(SlackApiMethods.ConversationsHistory, request =>
        {
            var first = request.Form["channel"] == FirstConversation;
            if (!first)
            {
                _time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            }

            return FakeSlackAnswer.Json(SlackJson.History(null, SlackJson.Message(Ts(2), first ? Anna : Bob, "hello")));
        });
        await SeedCursorsAsync(
            Conversation(FirstConversation, polledMinutesAgo: 60),
            Conversation(SecondConversation, polledMinutesAgo: 30));

        var result = await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.DistilledExternalIds.ShouldBe([$"{FakeSourceReader.UidValidity}:10", ChatMessageId.Build(FirstConversation, Ts(2))]);
        result.Distilled.ShouldBe(2);
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Count.ShouldBe(2);
        _slack.RequestsFor(SlackApiMethods.SearchMessages).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == SlackAccount)).LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        (await check.SourceAccounts.SingleAsync(account => account.Id == MailAccount)).LastError.ShouldBeNull();
        var cursors = await check.ChatCursors.Where(cursor => cursor.CursorKind == ChatCursorKind.Conversation).ToListAsync();
        cursors.Single(cursor => cursor.ConversationId == FirstConversation).LastTs.ShouldBe(Ts(2));
        cursors.Single(cursor => cursor.ConversationId == SecondConversation).LastTs.ShouldBe(Ts(10));
    }

    [Test]
    public async Task Time_spent_in_model_calls_does_not_count_against_the_slack_time_limit()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im(FirstConversation, Anna)));
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(null, SlackJson.Message(Ts(2), Anna, "hello")));
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies(SlackJson.Message(Ts(100), Bob, "waiting")));
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ChatMessageId.Build(Channel, Ts(100)),
            Platform = MessagePlatform.Slack, SenderName = string.Empty, SenderAddress = Bob, Subject = "#general",
            ReceivedUtc = Now.AddMinutes(-100), State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
        });
        await _context.SaveChangesAsync();
        await SeedCursorsAsync(Conversation(FirstConversation, polledMinutesAgo: 60));
        _distiller.NoteFactory = message =>
        {
            _time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            return new DistilledNote("Topic", "Gist", null, null, 3, "Reason", "en", NoteKind.Notification);
        };

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _distiller.DistilledExternalIds.ShouldBe([ChatMessageId.Build(FirstConversation, Ts(2)), ChatMessageId.Build(Channel, Ts(100))]);
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.SingleAsync(account => account.Id == SlackAccount)).LastError.ShouldBeNull();
    }

    [Test]
    public async Task At_most_the_name_lookup_cap_is_asked_from_slack_in_one_pass_including_the_re_read()
    {
        var senders = Enumerable.Range(0, SlackDefaults.MaxNameLookupsPerPass + 5).Select(number => $"U0US{number:D4}").ToList();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Mpim(Group)));
        _slack.OnJson(
            SlackApiMethods.ConversationsHistory,
            SlackJson.History(null, senders.Select((sender, index) => SlackJson.Message(Ts(index + 2), sender, "hello")).Reverse().ToArray()));
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies(SlackJson.Message(Ts(100), "U0LATE01", "waiting")));
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ChatMessageId.Build(Channel, Ts(100)),
            Platform = MessagePlatform.Slack, SenderName = string.Empty, SenderAddress = "U0LATE01", Subject = "#general",
            ReceivedUtc = Now.AddMinutes(-100), State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
        });
        await _context.SaveChangesAsync();
        await SeedCursorsAsync(Conversation(Group, polledMinutesAgo: 60, lastMinutesAgo: 90));

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).ShouldNotBeEmpty();
        _slack.RequestsFor(SlackApiMethods.UsersInfo).Count.ShouldBe(SlackDefaults.MaxNameLookupsPerPass);
        _distiller.Messages.Count(message => message.SenderName.Length == 0).ShouldBeGreaterThan(0);
    }

    [TestCase(false, "Sender type: person")]
    [TestCase(true, "Sender type: app or bot")]
    public async Task A_re_read_message_keeps_the_stored_sender_type_whatever_the_lookup_of_the_re_read_says(bool storedIsBot, string expected)
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.On(SlackApiMethods.UsersInfo, _ => storedIsBot
            ? FakeSlackAnswer.Json(SlackJson.User(null, "Anna", "anna"))
            : FakeSlackAnswer.Error("user_not_found"));
        _slack.OnJson(
            SlackApiMethods.ConversationsReplies,
            SlackJson.Replies(storedIsBot
                ? SlackJson.Message(Ts(100), Anna, "waiting")
                : SlackJson.Message(Ts(100), Anna, "waiting", botId: "B0APP001", botProfileName: "Workflow App")));
        _context.MessageRefs.Add(new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ChatMessageId.Build(Channel, Ts(100)),
            Platform = MessagePlatform.Slack, SenderName = string.Empty, SenderAddress = Anna, Subject = "#general",
            ReceivedUtc = Now.AddMinutes(-100), State = ProcessingState.Pending, CreatedUtc = Now, ChatContext = ChatContext.Mention,
            SenderIsBot = storedIsBot,
        });
        await _context.SaveChangesAsync();
        await SeedCursorsAsync();

        await CreatePipeline().RunOnceAsync(CancellationToken.None);

        var prompt = ChatDistillerPrompt.UserText(_distiller.Messages.Single());
        prompt.ShouldContain(expected, Case.Sensitive);
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.SingleAsync()).SenderIsBot.ShouldBe(storedIsBot);
    }

    private ChatCursor Conversation(string conversationId, int polledMinutesAgo, int lastMinutesAgo = 10) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Conversation, ConversationId = conversationId,
        ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = Ts(lastMinutesAgo), LastPolledUtc = Now.AddMinutes(-polledMinutesAgo),
    };

    private async Task SeedCursorsAsync(params ChatCursor[] cursors)
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.MentionSearch, ConversationId = string.Empty,
            ThreadTs = string.Empty, ConversationLabel = string.Empty, LastTs = Ts(200),
        });
        context.ChatCursors.AddRange(cursors);
        await context.SaveChangesAsync();
    }

    private DistillPipeline CreatePipeline()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        var reader = new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), NullLogger<SlackChatReader>.Instance);
        return new DistillPipeline(
            new SourceAccountRepository(_context), new MessageRepository(_context), new LlmUsageRepository(_context), _mailReader,
            reader, new ChatCursorRepository(_context), _distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(_context), _protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                NullLogger<MailboxCredentialResolver>.Instance),
            new FixedClock(Now), new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance, _time);
    }

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));
}
