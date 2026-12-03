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
/// Context lines obey the retention floor: a thread parent older than the floor whose reference (and with it its exclusion from AI)
/// was purged never becomes a context line again, neither in a followed thread nor for a mention, because the Slack reader uses no
/// message at or before the floor as context; and the message processor drops every context line older than the floor, or without a
/// readable Slack time, before a model call.
/// </summary>
[TestFixture]
public class RetentionFloorContextTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string TeamId = "T0TEAM01";
    private const string Channel = "C0CHAN01";
    private const string ChannelName = "general";
    private const string QueryField = "query";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const string NotASlackId = "x";
    private const int HoursAfterTheFloor = 12;
    private const int ParentImportance = 3;

    private static readonly DateTime Connected = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Now = Connected.AddDays(200);
    private static readonly DateTime Floor = RetentionFloor.Of(Now, PipelineDefaults.NoteRetentionDays);
    private static readonly DateTime Old = Floor.AddDays(-1);
    private static readonly DateTime Young = Floor.AddDays(1);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<object> _thread = [];
    private readonly List<object> _mentions = [];
    private FakeSlackHttpHandler _slack = null!;
    private FakeDistiller _distiller = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private DataProtectionSecretProtector _protector = null!;

    private static string ParentTs => SlackTimestamp.FromUtc(Old);

    private static string EarlierReplyTs => SlackTimestamp.FromUtc(Floor.AddHours(HoursAfterTheFloor));

    private static string ReplyTs => SlackTimestamp.FromUtc(Young);

    private static string ParentId => ChatMessageId.Build(Channel, ParentTs);

    [SetUp]
    public async Task SetUp()
    {
        _thread.Clear();
        _mentions.Clear();
        await TestDatabase.ResetAsync();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _distiller = new FakeDistiller();
        _clock = new MovableClock(Now);
        _time = new ManualTimeProvider(new DateTimeOffset(Now));
        _slack = new FakeSlackHttpHandler();
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Json(SlackJson.Conversations(null)));
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form[QueryField].StartsWith(MentionQueryStart, StringComparison.Ordinal)
                ? SlackJson.Search(1, 1, _mentions.ToArray())
                : SlackJson.Search(1, 1)));
        _slack.On(SlackApiMethods.ConversationsReplies, _ => FakeSlackAnswer.Json(SlackJson.Replies(_thread.ToArray())));
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(null, "Anna Example", "anna")));
        _thread.Add(SlackJson.Message(ParentTs, Bob, "<@U0SELF01> parent", threadTs: ParentTs, replyCount: 1));
        _thread.Add(SlackJson.Message(ReplyTs, Anna, "<@U0SELF01> reply", threadTs: ParentTs));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_purged_excluded_thread_parent_never_becomes_context_after_the_switch_to_distill()
    {
        await AddAccountAsync(SourceProcessingMode.NotifyOnly);
        await AddThreadCursorAsync();
        await CaptureThePurgeAndTheSwitchAsync();

        await RunPassAsync(CreateSlackReader());

        await TheReplyWasNotedWithoutTheParentAsync();
    }

    [Test]
    public async Task A_mention_with_a_purged_parent_gets_no_parent_line()
    {
        await AddAccountAsync(SourceProcessingMode.NotifyOnly);
        _mentions.Add(SlackJson.Match(Channel, ChannelName, ReplyTs, Anna, "<@U0SELF01> reply"));
        await CaptureThePurgeAndTheSwitchAsync();

        await RunPassAsync(CreateSlackReader());

        await TheReplyWasNotedWithoutTheParentAsync();
    }

    [Test]
    public async Task The_reader_hands_over_no_context_line_older_than_the_floor()
    {
        _thread.Insert(1, SlackJson.Message(EarlierReplyTs, Anna, "earlier reply", threadTs: ParentTs));
        var account = NewAccount(SourceProcessingMode.Distill);
        account.ChatBacklogBoundaryUtc = ChatBacklog.BoundaryFor(Connected);

        var result = await CreateSlackReader().FetchNewAsync(
            account, MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, [ThreadCursor()],
            new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), CancellationToken.None);

        var reply = result.Messages.Single(message => message.ExternalId == ChatMessageId.Build(Channel, ReplyTs));
        reply.Context.ShouldNotBeNull();
        reply.Context.ShouldNotContain(line => line.ExternalId == ParentId);
        reply.Context.ShouldContain(line => line.ExternalId == ChatMessageId.Build(Channel, EarlierReplyTs));
    }

    [Test]
    public async Task The_processor_drops_a_context_line_older_than_the_floor_or_without_a_time()
    {
        await AddAccountAsync(SourceProcessingMode.Distill);
        var youngLine = new ChatContextLine(ChatMessageId.Build(Channel, EarlierReplyTs), "Anna", "young line");
        var reader = new FakeChatSourceReader();
        reader.MessagesByAccount[SlackAccount] =
        [
            new SourceMessage(
                0, ChatMessageId.Build(Channel, ReplyTs), "Anna", Anna, "#general", Young, "reply", false, MessagePlatform.Slack,
                ChatContext.Mention,
                [new ChatContextLine(ParentId, "Bob", "old line"), youngLine, new ChatContextLine(NotASlackId, "Bob", "line without a time")]),
        ];

        await RunPassAsync(reader);

        var context = _distiller.Messages.Single().Context;
        context.ShouldNotBeNull();
        context.Select(line => line.ExternalId).ShouldBe(new[] { youngLine.ExternalId });
    }

    private async Task CaptureThePurgeAndTheSwitchAsync()
    {
        var parent = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, ExternalId = ParentId, Platform = MessagePlatform.Slack,
            SenderName = string.Empty, SenderAddress = Bob, Subject = "#general", ReceivedUtc = Old, State = ProcessingState.Distilled,
            CreatedUtc = Old, ChatContext = ChatContext.Mention, ExcludedFromAi = true,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(parent);
        context.MessageNotes.Add(new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = parent.Id, Topic = "Parent", Gist = "Parent", Importance = ParentImportance,
            Reason = "Mention", Language = "en", CreatedUtc = Old, ExpiresUtc = Old.AddDays(PipelineDefaults.NoteRetentionDays),
            WithoutAi = true, GistKind = NoteGistKind.Preview,
        });
        await context.SaveChangesAsync();
        await context.MessageRefs.Where(message => message.Id == parent.Id).ExecuteDeleteAsync();
        await context.SourceAccounts.Where(account => account.Id == SlackAccount)
            .ExecuteUpdateAsync(setters => setters.SetProperty(account => account.ProcessingMode, SourceProcessingMode.Distill));
    }

    private async Task TheReplyWasNotedWithoutTheParentAsync()
    {
        await using var check = TestDatabase.CreateContext();
        var reply = await check.MessageRefs.AsNoTracking().SingleAsync();
        reply.ExternalId.ShouldBe(ChatMessageId.Build(Channel, ReplyTs));
        (await check.MessageNotes.CountAsync(note => note.MessageRefId == reply.Id)).ShouldBe(1);
        var distilled = _distiller.Messages.Single();
        (distilled.Context ?? []).ShouldNotContain(line => line.ExternalId == ParentId);
    }

    private static ChatCursor ThreadCursor() => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Thread, ConversationId = Channel,
        ThreadTs = ParentTs, ConversationLabel = "#general", LastTs = ParentTs, FollowUntilUtc = Now.AddDays(1),
    };

    private static async Task AddThreadCursorAsync()
    {
        await using var context = TestDatabase.CreateContext();
        context.ChatCursors.Add(ThreadCursor());
        await context.SaveChangesAsync();
    }

    private SourceAccount NewAccount(SourceProcessingMode mode) => new()
    {
        Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
        Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
        CreatedUtc = Connected, ExternalTeamId = TeamId, ExternalUserId = Self, ProcessingMode = mode,
    };

    private async Task AddAccountAsync(SourceProcessingMode mode)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(NewAccount(mode));
        await context.SaveChangesAsync();
    }

    private SlackChatReader CreateSlackReader()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        return new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), _clock, NullLogger<SlackChatReader>.Instance);
    }

    private async Task<PipelineRunResult> RunPassAsync(IChatSourceReader reader)
    {
        await using var context = TestDatabase.CreateContext();
        var accounts = new SourceAccountRepository(context);
        var pipeline = new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(), reader,
            new ChatCursorRepository(context), _distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }), NullLogger<MailboxCredentialResolver>.Instance),
            _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance, _time);
        return await pipeline.RunOnceAsync(CancellationToken.None);
    }
}
