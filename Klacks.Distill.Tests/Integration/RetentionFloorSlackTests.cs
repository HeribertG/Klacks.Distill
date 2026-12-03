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
/// The retention floor on every Slack reader path, over the real Slack reader and the fake Slack: a re-created or a stored
/// conversation cursor reads from the floor, a history answer that ignores <c>oldest</c> is filtered by the reader's own cursor, the
/// mention search and a followed thread take nothing older than the floor, and an open backlog is left alone. The reader itself leaves
/// the old message out (<c>Fetched</c> counts only the young one), no reference of it is stored and the cursors move over it.
/// </summary>
[TestFixture]
public class RetentionFloorSlackTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string TeamId = "T0TEAM01";
    private const string Conversation = "D0DM00001";
    private const string Channel = "C0CHAN01";
    private const string ChannelName = "general";
    private const string OldestField = "oldest";
    private const string QueryField = "query";
    private const string TsField = "ts";
    private const string ThreadTsField = "thread_ts";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const int BacklogDaysBeforeBoundary = 3;

    private static readonly DateTime Connected = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Connected.AddDays(200);
    private static readonly DateTime Floor = RetentionFloor.Of(Now, PipelineDefaults.NoteRetentionDays);
    private static readonly DateTime Old = Floor.AddDays(-1);
    private static readonly DateTime Young = Floor.AddDays(1);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<object> _history = [];
    private readonly List<object> _mentions = [];
    private readonly List<object> _replies = [];
    private bool _ignoreOldest;
    private FakeSlackHttpHandler _slack = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private DataProtectionSecretProtector _protector = null!;

    private static string OldTs => SlackTimestamp.FromUtc(Old);

    private static string YoungTs => SlackTimestamp.FromUtc(Young);

    private static string FloorTs => SlackTimestamp.FromUtc(Floor);

    [SetUp]
    public async Task SetUp()
    {
        _history.Clear();
        _mentions.Clear();
        _replies.Clear();
        _ignoreOldest = false;
        await TestDatabase.ResetAsync();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _clock = new MovableClock(Now);
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _slack = new FakeSlackHttpHandler();
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Json(SlackJson.Conversations(null, SlackJson.Im(Conversation, Anna))));
        _slack.On(SlackApiMethods.ConversationsHistory, request =>
        {
            var oldest = _ignoreOldest ? null : request.Form.GetValueOrDefault(OldestField);
            return FakeSlackAnswer.Json(SlackJson.History(null, _history.Where(message => SlackTimestamp.IsNewer(TsOf(message), oldest)).ToArray()));
        });
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form[QueryField].StartsWith(MentionQueryStart, StringComparison.Ordinal)
                ? SlackJson.Search(1, 1, _mentions.ToArray())
                : SlackJson.Search(1, 1)));
        _slack.On(SlackApiMethods.ConversationsReplies, request => FakeSlackAnswer.Json(SlackJson.Replies(RepliesFor(request.Form[TsField]))));
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(null, "Anna Example", "anna")));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_recreated_conversation_cursor_reads_from_the_floor()
    {
        await AddAccountAsync(Connected);
        _history.AddRange([DirectMessage(YoungTs), DirectMessage(OldTs)]);

        var result = await RunPassAsync();

        _slack.RequestsFor(SlackApiMethods.ConversationsHistory)[^1].Form[OldestField].ShouldBe(FloorTs);
        await OnlyTheYoungMessageWasTakenAsync(result, ChatMessageId.Build(Conversation, OldTs), ChatMessageId.Build(Conversation, YoungTs));
        await ConversationCursorMovedOverTheOldMessageAsync();
        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_stored_conversation_cursor_older_than_the_floor_is_lifted_to_it()
    {
        await AddAccountAsync(Connected);
        await AddCursorAsync(ConversationCursor(SlackTimestamp.FromUtc(Connected.AddDays(1))));
        _history.AddRange([DirectMessage(YoungTs), DirectMessage(OldTs)]);

        var result = await RunPassAsync();

        _slack.RequestsFor(SlackApiMethods.ConversationsHistory)[^1].Form[OldestField].ShouldBe(FloorTs);
        await OnlyTheYoungMessageWasTakenAsync(result, ChatMessageId.Build(Conversation, OldTs), ChatMessageId.Build(Conversation, YoungTs));
        await ConversationCursorMovedOverTheOldMessageAsync();
        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_history_answer_that_ignores_oldest_is_filtered_by_the_readers_own_cursor()
    {
        await AddAccountAsync(Connected);
        await AddCursorAsync(ConversationCursor(SlackTimestamp.FromUtc(Connected.AddDays(1))));
        _ignoreOldest = true;
        _history.AddRange([DirectMessage(YoungTs), DirectMessage(OldTs)]);

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, ChatMessageId.Build(Conversation, OldTs), ChatMessageId.Build(Conversation, YoungTs));
        await ConversationCursorMovedOverTheOldMessageAsync();
        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_mention_older_than_the_floor_is_not_taken()
    {
        await AddAccountAsync(Connected);
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Json(SlackJson.Conversations(null)));
        _mentions.AddRange(
        [
            SlackJson.Match(Channel, ChannelName, YoungTs, Anna, "<@U0SELF01> young"),
            SlackJson.Match(Channel, ChannelName, OldTs, Anna, "<@U0SELF01> old"),
        ]);
        _replies.AddRange([SlackJson.Message(YoungTs, Anna, "<@U0SELF01> young"), SlackJson.Message(OldTs, Anna, "<@U0SELF01> old")]);

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, ChatMessageId.Build(Channel, OldTs), ChatMessageId.Build(Channel, YoungTs));
        await using (var check = TestDatabase.CreateContext())
        {
            var mention = await check.ChatCursors.AsNoTracking().SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch);
            SlackTimestamp.Compare(mention.LastTs, FloorTs).ShouldBeGreaterThanOrEqualTo(0);
        }

        await ASecondPassStoresNothingNewAsync();
    }

    [Test]
    public async Task A_followed_thread_takes_only_replies_newer_than_the_floor()
    {
        await AddAccountAsync(Connected);
        var parentTs = SlackTimestamp.FromUtc(Old.AddDays(-1));
        await AddCursorAsync(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Thread, ConversationId = Conversation,
            ThreadTs = parentTs, ConversationLabel = "Anna", LastTs = parentTs, FollowUntilUtc = Now.AddDays(1),
        });
        _replies.AddRange(
        [
            SlackJson.Message(parentTs, Anna, "parent", threadTs: parentTs, replyCount: 2),
            SlackJson.Message(OldTs, Anna, "old reply", threadTs: parentTs),
            SlackJson.Message(YoungTs, Anna, "young reply", threadTs: parentTs),
        ]);

        var result = await RunPassAsync();

        await OnlyTheYoungMessageWasTakenAsync(result, ChatMessageId.Build(Conversation, OldTs), ChatMessageId.Build(Conversation, YoungTs));
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.AsNoTracking().SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.Thread)).LastTs.ShouldBe(YoungTs);
    }

    [Test]
    public async Task The_floor_leaves_an_open_backlog_alone()
    {
        _clock.UtcNow = Connected;
        await AddAccountAsync(Connected);
        var boundary = ChatBacklog.BoundaryFor(Connected);
        var backlogTs = SlackTimestamp.FromUtc(boundary.AddDays(-BacklogDaysBeforeBoundary));
        _history.Add(DirectMessage(backlogTs));

        await RunPassAsync();

        _slack.RequestsFor(SlackApiMethods.ConversationsHistory)[^1].Form[OldestField]
            .ShouldBe(SlackTimestamp.FromUtc(ChatBacklog.WindowStart(boundary)));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AsNoTracking().SingleAsync()).ExternalId.ShouldBe(ChatMessageId.Build(Conversation, backlogTs));
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).ChatBacklogTaken.ShouldBe(1);
    }

    private static object DirectMessage(string ts) => SlackJson.Message(ts, Anna, "hello text-marker-3e8a");

    private static string TsOf(object message) => (string)((Dictionary<string, object?>)message)[TsField]!;

    private object[] RepliesFor(string ts) =>
        _replies.Where(message => TsOf(message) == ts || ThreadTsOf(message) == ts).ToArray();

    private static string? ThreadTsOf(object message) => (string?)((Dictionary<string, object?>)message)[ThreadTsField];

    private static ChatCursor ConversationCursor(string lastTs) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Conversation, ConversationId = Conversation,
        ThreadTs = string.Empty, ConversationLabel = "Anna", LastTs = lastTs,
    };

    private async Task OnlyTheYoungMessageWasTakenAsync(PipelineRunResult result, string oldId, string youngId)
    {
        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.AnyAsync(message => message.ExternalId == oldId)).ShouldBeFalse();
        var young = await check.MessageRefs.AsNoTracking().SingleAsync();
        young.ExternalId.ShouldBe(youngId);
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == young.Id)).ShouldBe(1);
        result.Fetched.ShouldBe(1);
    }

    private static async Task ConversationCursorMovedOverTheOldMessageAsync()
    {
        await using var check = TestDatabase.CreateContext();
        var cursor = await check.ChatCursors.AsNoTracking().SingleAsync(stored => stored.CursorKind == ChatCursorKind.Conversation);
        SlackTimestamp.Compare(cursor.LastTs, FloorTs).ShouldBeGreaterThanOrEqualTo(0);
    }

    private async Task ASecondPassStoresNothingNewAsync()
    {
        await RunPassAsync();

        await using var check = TestDatabase.CreateContext();
        (await check.MessageRefs.CountAsync()).ShouldBe(1);
        (await check.MessageNotes.CountAsync()).ShouldBe(1);
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastError.ShouldBeNull();
    }

    private async Task AddAccountAsync(DateTime createdUtc)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
            CreatedUtc = createdUtc, ExternalTeamId = TeamId, ExternalUserId = Self,
        });
        await context.SaveChangesAsync();
    }

    private static async Task AddCursorAsync(ChatCursor cursor)
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(cursor);
        await context.SaveChangesAsync();
    }

    private async Task<PipelineRunResult> RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        var reader = new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), _clock, NullLogger<SlackChatReader>.Instance);
        var accounts = new SourceAccountRepository(context);
        return new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(), reader,
            new ChatCursorRepository(context), new FakeDistiller(), new FakeBulkChecker(),
            new MailboxCredentialResolver(
                accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }), NullLogger<MailboxCredentialResolver>.Instance),
            _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance, _time);
    }
}
