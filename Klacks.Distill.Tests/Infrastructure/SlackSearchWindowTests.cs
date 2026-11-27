// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Integration;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The search walk over mentions against a fake Slack search that sorts as asked (<c>sort_dir</c>) and pages by 100: a walk capped by
/// its page limit continues where it stopped in the next pass (an account whose closed backlog boundary lies before the matches), so
/// every match is delivered exactly once, and mentions the first pass skipped (backlog beyond the budget) do not come back in a later
/// pass of the same account once its backlog count has been written back.
/// </summary>
[TestFixture]
public class SlackSearchWindowTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string MentionChannel = "C0MEN0001";
    private const string DirectChannel = "D0CONV01";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const string AscendingSort = "asc";
    private const int PageSize = 100;

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid AccountId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<int> _mentionMinutes = [];
    private FakeSlackHttpHandler _slack = null!;
    private SlackChatReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _mentionMinutes.Clear();
        _slack = new FakeSlackHttpHandler();
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(null));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies());
        _slack.On(SlackApiMethods.SearchMessages, request => FakeSlackAnswer.Json(
            request.Form["query"].StartsWith(MentionQueryStart, StringComparison.Ordinal)
                ? MentionPage(int.Parse(request.Form["page"]), request.Form["sort_dir"] == AscendingSort)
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
    public async Task Later_mentions_after_the_boundary_beyond_the_page_limit_are_all_delivered_across_later_passes_exactly_once()
    {
        const int Matches = 350;
        _mentionMinutes.AddRange(Enumerable.Range(1, Matches));
        IReadOnlyList<ChatCursor> cursors = [MentionCursor(Matches + 10)];
        var delivered = new List<string>();
        var account = Account();
        account.ChatBacklogBoundaryUtc = Now.AddMinutes(-(Matches + 10));
        account.ChatBacklogClosedUtc = Now.AddMinutes(-(Matches + 10));

        for (var pass = 0; pass < Matches && delivered.Count < Matches; pass++)
        {
            var result = await FetchAsync(cursors, delivered, account);
            result.Messages.ShouldNotBeEmpty();
            delivered.AddRange(result.Messages.Select(message => message.ExternalId));
            cursors = result.Cursors;
        }

        delivered.Count.ShouldBe(Matches);
        delivered.Distinct(StringComparer.Ordinal).Count().ShouldBe(Matches);
        _slack.RequestsFor(SlackApiMethods.SearchMessages).ShouldAllBe(request => request.Form["sort_dir"] == AscendingSort);
    }

    [Test]
    public async Task Mentions_the_first_pass_skipped_as_too_old_do_not_come_back_in_a_later_pass()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im(DirectChannel, Anna)));
        _slack.OnJson(
            SlackApiMethods.ConversationsHistory,
            SlackJson.History(null, Enumerable.Range(1, 60).Select(minutes => SlackJson.Message(Ts(minutes), Anna, $"dm {minutes}")).ToArray()));
        _mentionMinutes.AddRange(Enumerable.Range(100, SlackDefaults.MaxMentionRepliesCallsPerPass + 5));

        var account = Account();
        account.ChatBacklogBoundaryUtc = Now;

        var first = await FetchAsync([], [], account);
        first.Messages.Count(message => message.ChatContext == ChatContext.Mention).ShouldBe(SlackDefaults.FirstRunBacklogMessages / 2);
        first.Messages.Count(message => message.ChatContext == ChatContext.DirectMessage).ShouldBe(SlackDefaults.FirstRunBacklogMessages / 2);
        first.SkippedFirstRun.ShouldBeGreaterThan(0);
        account.ChatBacklogTaken += first.Messages.Count(message => message.IsChatBacklog);
        account.ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);

        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(null));
        var second = await FetchAsync(first.Cursors, first.Messages.Select(message => message.ExternalId).ToList(), account);

        second.Messages.ShouldBeEmpty();
    }

    private Task<ChatFetchResult> FetchAsync(IReadOnlyList<ChatCursor> cursors, IReadOnlyCollection<string> known, SourceAccount? account = null) =>
        _reader.FetchNewAsync(
            account ?? Account(), MailboxCredential.AccessToken(Token), SourceProcessingMode.Distill, cursors, known.ToHashSet(StringComparer.Ordinal),
            new HashSet<string>(StringComparer.Ordinal), CancellationToken.None);

    private string MentionPage(int page, bool ascending)
    {
        var ordered = ascending ? _mentionMinutes.OrderByDescending(minutes => minutes) : _mentionMinutes.OrderBy(minutes => minutes);
        var pages = Math.Max(1, (_mentionMinutes.Count + PageSize - 1) / PageSize);
        var matches = ordered.Skip((page - 1) * PageSize).Take(PageSize)
            .Select(minutesAgo => SlackJson.Match(MentionChannel, "general", Ts(minutesAgo), Bob, $"<@{Self}> {minutesAgo}"))
            .ToArray();
        return SlackJson.Search(page, pages, matches);
    }

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));

    private static SourceAccount Account() => new()
    {
        Id = AccountId, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack", Host = "example.slack.com",
        UserName = "me", IsEnabled = true, ExternalTeamId = "T0TEAM01", ExternalUserId = Self,
    };

    private static ChatCursor MentionCursor(int lastMinutesAgo) => new()
    {
        Id = Guid.NewGuid(), SourceAccountId = AccountId, CursorKind = ChatCursorKind.MentionSearch, LastTs = Ts(lastMinutesAgo),
    };
}
