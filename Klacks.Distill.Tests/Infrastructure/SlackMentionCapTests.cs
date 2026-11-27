// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The mention walk reads at most <see cref="SlackDefaults.MaxMentionRepliesCallsPerPass"/> threads per pass, against a fake Slack
/// holding 300 mentions on three search pages. All of them are older than the backlog boundary of a first pass: that pass and the
/// next ones take the newest until the backlog budget is used, and no older one comes later. On a later pass with a closed backlog
/// (boundary before the mentions) they are taken oldest first and the mention cursor never passes a mention that was not read.
/// </summary>
[TestFixture]
public class SlackMentionCapTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Bob = "U0BOBB01";
    private const string MentionChannel = "C0MEN0001";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const int MentionCount = 300;
    private const int PageSize = 100;
    private const int Pages = 3;
    private const int LaterPasses = 5;

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private FakeSlackHttpHandler _slack = null!;
    private SlackChatReader _reader = null!;
    private int _repliesBefore;

    [SetUp]
    public void SetUp()
    {
        _slack = new FakeSlackHttpHandler();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies());
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form["query"].StartsWith(MentionQueryStart, StringComparison.Ordinal)
                ? MentionPage(int.Parse(request.Form["page"]))
                : SlackJson.Search(1, 1)));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(new LogCapture()));
        _reader = new SlackChatReader(
            client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), new CapturingLogger<SlackChatReader>(new LogCapture()));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_later_pass_reads_the_oldest_mentions_up_to_the_cap_and_the_cursor_stops_before_the_rest()
    {
        var result = await FetchAsync([MentionCursor(MentionCount + 10)], known: [], account: ClosedBacklogAccount(MentionCount + 10));

        RepliesCalls().ShouldBe(SlackDefaults.MaxMentionRepliesCallsPerPass);
        MinutesOf(result).ShouldBe(Range(MentionCount, SlackDefaults.MaxMentionRepliesCallsPerPass));
        MentionCursorOf(result).LastTs.ShouldBe(Ts(MentionCount - SlackDefaults.MaxMentionRepliesCallsPerPass + 1));
    }

    [Test]
    public async Task The_first_pass_reads_the_newest_mentions_and_later_passes_take_only_what_is_left_of_the_backlog_budget()
    {
        var account = Account(boundaryUtc: Now);
        var first = await FetchAsync([], known: [], account: account);

        RepliesCalls().ShouldBe(SlackDefaults.MaxMentionRepliesCallsPerPass);
        MinutesOf(first).ShouldBe(Range(SlackDefaults.MaxMentionRepliesCallsPerPass, SlackDefaults.MaxMentionRepliesCallsPerPass));
        var cursor = MentionCursorOf(first);
        (cursor.LastTs is null || !SlackTimestamp.IsNewer(cursor.LastTs, Ts(MentionCount))).ShouldBeTrue();

        var captured = first.Messages.Select(message => message.ExternalId).ToHashSet(StringComparer.Ordinal);
        account.ChatBacklogTaken += first.Messages.Count(message => message.IsChatBacklog);
        var cursors = first.Cursors;
        for (var pass = 0; pass < LaterPasses; pass++)
        {
            var next = await FetchAsync(cursors, captured, account);
            next.Messages.ShouldAllBe(message => !captured.Contains(message.ExternalId));
            captured.UnionWith(next.Messages.Select(message => message.ExternalId));
            account.ChatBacklogTaken += next.Messages.Count(message => message.IsChatBacklog);
            cursors = next.Cursors;
        }

        captured.Order(StringComparer.Ordinal).ShouldBe(Range(SlackDefaults.FirstRunBacklogMessages, SlackDefaults.FirstRunBacklogMessages));
        account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_time_limit_inside_the_mention_walk_defers_every_match_not_yet_read_so_the_cursor_stays_in_front_of_them()
    {
        const int CancelAtCall = 11;
        using var limit = new CancellationTokenSource();
        var calls = 0;
        _slack.On(SlackApiMethods.ConversationsReplies, _ =>
        {
            if (++calls == CancelAtCall)
            {
                limit.Cancel();
            }

            return FakeSlackAnswer.Json(SlackJson.Replies());
        });

        var result = await FetchAsync([], known: [], cancellationToken: limit.Token);

        result.LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        result.Messages.Count.ShouldBe(CancelAtCall - 1);
        var cursor = MentionCursorOf(result);
        (cursor.LastTs is null || !SlackTimestamp.IsNewer(cursor.LastTs, Ts(MentionCount))).ShouldBeTrue();
    }

    private Task<ChatFetchResult> FetchAsync(
        IReadOnlyList<ChatCursor> cursors, IReadOnlyCollection<string> known, SourceAccount? account = null,
        CancellationToken cancellationToken = default)
    {
        _repliesBefore = _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count;
        return _reader.FetchNewAsync(
            account ?? Account(), MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, cursors,
            known.ToHashSet(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), cancellationToken);
    }

    private int RepliesCalls() => _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Count - _repliesBefore;

    private static string MentionPage(int page)
    {
        var matches = Enumerable.Range((page - 1) * PageSize + 1, PageSize)
            .Select(minutesAgo => SlackJson.Match(MentionChannel, "general", Ts(minutesAgo), Bob, $"<@{Self}> {minutesAgo}"))
            .ToArray();
        return SlackJson.Search(page, Pages, matches);
    }

    private static IReadOnlyList<string> MinutesOf(ChatFetchResult result) =>
        result.Messages.Select(message => message.ExternalId).Order(StringComparer.Ordinal).ToList();

    private static IReadOnlyList<string> Range(int oldestMinutesAgo, int count) =>
        Enumerable.Range(oldestMinutesAgo - count + 1, count)
            .Select(minutesAgo => ChatMessageId.Build(MentionChannel, Ts(minutesAgo)))
            .Order(StringComparer.Ordinal)
            .ToList();

    private static ChatCursor MentionCursorOf(ChatFetchResult result) =>
        result.Cursors.Single(cursor => cursor.CursorKind == ChatCursorKind.MentionSearch);

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));

    private static SourceAccount Account(DateTime? boundaryUtc = null) => new()
    {
        Id = AccountId, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
        UserName = "me", IsEnabled = true, ExternalTeamId = "T0TEAM01", ExternalUserId = Self, ChatBacklogBoundaryUtc = boundaryUtc,
    };

    private static SourceAccount ClosedBacklogAccount(int boundaryMinutesAgo)
    {
        var account = Account(Now.AddMinutes(-boundaryMinutesAgo));
        account.ChatBacklogClosedUtc = Now.AddMinutes(-boundaryMinutesAgo);
        return account;
    }

    private static ChatCursor MentionCursor(int lastMinutesAgo) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.MentionSearch, LastTs = Ts(lastMinutesAgo),
    };
}
