// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.Slack;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the client against the fake Slack; nothing reaches slack.com. Every test that gets an answer also checks that no token, no
/// message text and no Slack error text reaches the log.
/// </summary>
[TestFixture]
public class SlackApiClientTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string TextMarker = "message-text-marker-7b8c";
    private const string UnknownErrorMarker = "weird_error_marker_9d0e";
    private const string TeamId = "T0TEAM01";
    private const string UserId = "U0SELF01";
    private const string Channel = "D0CONV01";
    private const int ShortWaitSeconds = 5;
    private const int LongWaitSeconds = 120;

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeSlackHttpHandler _slack = null!;
    private ImmediateSlackRequestPacer _pacer = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _slack = new FakeSlackHttpHandler();
        _pacer = new ImmediateSlackRequestPacer();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task Every_call_is_a_post_to_the_fixed_api_host_with_the_token_only_in_the_authorization_header()
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(TeamId, "Example", UserId, "anna", "https://example.slack.com/"));

        await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None);

        var request = _slack.Requests.Single();
        request.HttpMethod.ShouldBe(HttpMethod.Post);
        request.Uri.AbsoluteUri.ShouldBe("https://slack.com/api/auth.test");
        request.AuthorizationScheme.ShouldBe("Bearer");
        request.AuthorizationParameter.ShouldBe(Token);
        request.Uri.AbsoluteUri.ShouldNotContain(Token);
        request.Body.ShouldNotContain(Token);
        _pacer.Turns.ShouldBe([SlackApiMethods.AuthTest]);
    }

    [Test]
    public async Task Auth_test_gives_the_identity_with_the_workspace_domain()
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(TeamId, "Example Team", UserId, "anna", "https://example.slack.com/"));

        var result = await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        result.Value!.TeamId.ShouldBe(TeamId);
        result.Value.TeamName.ShouldBe("Example Team");
        result.Value.UserId.ShouldBe(UserId);
        result.Value.UserName.ShouldBe("anna");
        result.Value.WorkspaceDomain.ShouldBe("example.slack.com");
        result.Value.WorkspaceUrl.ShouldBe("https://example.slack.com/");
    }

    [TestCase("", UserId)]
    [TestCase(TeamId, "")]
    [TestCase("T0-NOT-AN-ID", UserId)]
    public async Task An_auth_answer_without_usable_ids_is_a_failure(string teamId, string userId)
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(teamId, "Example", userId, "anna", "https://example.slack.com/"));

        (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Kind.ShouldBe(SlackCallKind.Failed);
    }

    [TestCase("invalid_auth", SlackCallKind.SignInRequired)]
    [TestCase("token_revoked", SlackCallKind.SignInRequired)]
    [TestCase("account_inactive", SlackCallKind.SignInRequired)]
    [TestCase("not_authed", SlackCallKind.SignInRequired)]
    [TestCase("missing_scope", SlackCallKind.MissingScope)]
    [TestCase("enterprise_is_restricted", SlackCallKind.SearchUnavailable)]
    [TestCase("not_in_channel", SlackCallKind.ConversationGone)]
    [TestCase("channel_not_found", SlackCallKind.ConversationGone)]
    [TestCase("thread_not_found", SlackCallKind.ConversationGone)]
    [TestCase(UnknownErrorMarker, SlackCallKind.Failed)]
    public async Task An_error_answer_is_mapped_to_its_kind(string error, SlackCallKind kind)
    {
        _slack.Enqueue(SlackApiMethods.ConversationsHistory, FakeSlackAnswer.Error(error));

        var result = await CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 10, CancellationToken.None);

        result.Kind.ShouldBe(kind);
        result.Value.ShouldBeNull();
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_429_with_a_short_retry_after_is_waited_for_once_and_retried()
    {
        _slack.Enqueue(SlackApiMethods.ConversationsHistory, FakeSlackAnswer.RateLimited(ShortWaitSeconds));
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(null, SlackJson.Message("1.000002", "U0ANNA01", TextMarker)));

        var result = await CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 10, CancellationToken.None);

        result.IsOk.ShouldBeTrue();
        _pacer.Delays.ShouldBe([TimeSpan.FromSeconds(ShortWaitSeconds)]);
        _slack.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_429_with_a_long_retry_after_is_reported_without_waiting()
    {
        _slack.Enqueue(SlackApiMethods.ConversationsHistory, FakeSlackAnswer.RateLimited(LongWaitSeconds));

        var result = await CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 10, CancellationToken.None);

        result.Kind.ShouldBe(SlackCallKind.RateLimited);
        result.RetryAfterSeconds.ShouldBe(LongWaitSeconds);
        _pacer.Delays.ShouldBeEmpty();
        _slack.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_second_429_after_the_wait_is_reported()
    {
        _slack.Enqueue(SlackApiMethods.ConversationsHistory, FakeSlackAnswer.RateLimited(ShortWaitSeconds));
        _slack.Enqueue(SlackApiMethods.ConversationsHistory, FakeSlackAnswer.RateLimited(ShortWaitSeconds));

        var result = await CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 10, CancellationToken.None);

        result.Kind.ShouldBe(SlackCallKind.RateLimited);
        _slack.Requests.Count.ShouldBe(2);
    }

    [Test]
    public async Task A_server_error_a_network_failure_and_an_unreadable_answer_are_failures()
    {
        _slack.Enqueue(SlackApiMethods.AuthTest, new FakeSlackAnswer(HttpStatusCode.ServiceUnavailable, TextMarker));
        _slack.Enqueue(SlackApiMethods.AuthTest, FakeSlackAnswer.Json("<html>" + TextMarker));

        (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Kind.ShouldBe(SlackCallKind.Failed);
        (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Kind.ShouldBe(SlackCallKind.Failed);
        (await CreateClient(new ThrowingHttpMessageHandler(new HttpRequestException(TextMarker))).AuthTestAsync(AccountId, Token, CancellationToken.None))
            .Kind.ShouldBe(SlackCallKind.Failed);
        LogShowsNoSecret();
    }

    [Test]
    public async Task Conversations_are_read_with_the_direct_types_and_the_next_cursor()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations("next-page", SlackJson.Im("D0CONV01", "U0ANNA01"), SlackJson.Mpim("G0GROUP1")));

        var result = await CreateClient().ListDirectConversationsAsync(AccountId, Token, "this-page", 999, CancellationToken.None);

        result.Value!.Items.ShouldBe([new SlackConversation("D0CONV01", false, "U0ANNA01"), new SlackConversation("G0GROUP1", true, null)]);
        result.Value.NextCursor.ShouldBe("next-page");
        var form = _slack.Requests.Single().Form;
        form["types"].ShouldBe("im,mpim");
        form["exclude_archived"].ShouldBe("true");
        form["limit"].ShouldBe("999");
        form["cursor"].ShouldBe("this-page");
    }

    [Test]
    public async Task An_empty_next_cursor_means_no_further_page()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im("D0CONV01", "U0ANNA01")));

        var result = await CreateClient().ListDirectConversationsAsync(AccountId, Token, null, 999, CancellationToken.None);

        result.Value!.NextCursor.ShouldBeNull();
        _slack.Requests.Single().Form.ContainsKey("cursor").ShouldBeFalse();
    }

    [Test]
    public async Task History_messages_keep_their_fields_and_slacks_order()
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(
            "older",
            SlackJson.Message("1.000003", "U0ANNA01", TextMarker, threadTs: "1.000003", replyCount: 2),
            SlackJson.Message("1.000002", null, "joined", subtype: "channel_join"),
            SlackJson.Message("1.000001", null, "bot says", botId: "B0BOT001"),
            SlackJson.Message("1.000000", "U0ANNA01", string.Empty, subtype: "file_share", fileMimeType: "image/png"),
            SlackJson.Message("not-a-ts", "U0ANNA01", "dropped")));

        var result = await CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 200, CancellationToken.None);

        result.Value!.Items.Select(message => message.Ts).ShouldBe(["1.000003", "1.000002", "1.000001", "1.000000"]);
        result.Value.Items[0].ShouldBe(new SlackMessage("1.000003", "U0ANNA01", TextMarker, null, null, "1.000003", 2));
        result.Value.Items[3].FirstFileMimeType.ShouldBe("image/png");
        result.Value.Items[1].Subtype.ShouldBe("channel_join");
        result.Value.Items[2].BotId.ShouldBe("B0BOT001");
        result.Value.NextCursor.ShouldBe("older");
        var form = _slack.Requests.Single().Form;
        form["channel"].ShouldBe(Channel);
        form["oldest"].ShouldBe("1.000000");
        form["limit"].ShouldBe("200");
    }

    [Test]
    public async Task Replies_send_channel_ts_and_the_optional_oldest()
    {
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies(SlackJson.Message("1.000001", "U0ANNA01", "parent", threadTs: "1.000001", replyCount: 1)));

        await CreateClient().RepliesAsync(AccountId, Token, "C0CHAN01", "1.000001", "1.000005", 50, null, CancellationToken.None);
        await CreateClient().RepliesAsync(AccountId, Token, "C0CHAN01", "1.000001", null, 1, null, CancellationToken.None);

        var forms = _slack.Requests.Select(request => request.Form).ToList();
        forms[0]["channel"].ShouldBe("C0CHAN01");
        forms[0]["ts"].ShouldBe("1.000001");
        forms[0]["oldest"].ShouldBe("1.000005");
        forms[0]["limit"].ShouldBe("50");
        forms[1].ContainsKey("oldest").ShouldBeFalse();
    }

    [Test]
    public async Task Search_sorts_by_timestamp_descending_and_reads_matches_and_paging()
    {
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(2, 3, SlackJson.Match("C0CHAN01", "general", "1.000009", "U0ANNA01", TextMarker)));

        var result = await CreateClient().SearchMessagesAsync(AccountId, Token, "<@U0SELF01> after:2026-11-19", 2, 100, CancellationToken.None);

        result.Value!.Matches.ShouldBe([new SlackSearchMatch("C0CHAN01", "general", "1.000009", "U0ANNA01", TextMarker)]);
        result.Value.Page.ShouldBe(2);
        result.Value.Pages.ShouldBe(3);
        var form = _slack.Requests.Single().Form;
        form["query"].ShouldBe("<@U0SELF01> after:2026-11-19");
        form["sort"].ShouldBe("timestamp");
        form["sort_dir"].ShouldBe("desc");
        form["count"].ShouldBe("100");
        form["page"].ShouldBe("2");
    }

    [TestCase("Anna", "Anna Muster", "anna", "Anna")]
    [TestCase("", "Anna Muster", "anna", "Anna Muster")]
    [TestCase(null, null, "anna", "anna")]
    public async Task The_display_name_comes_from_the_profile_then_the_real_name_then_the_name(
        string? displayName, string? realName, string name, string expected)
    {
        _slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User(displayName, realName, name));

        var result = await CreateClient().UserDisplayNameAsync(AccountId, Token, "U0ANNA01", CancellationToken.None);

        result.Value.ShouldBe(expected);
        _slack.Requests.Single().Form["user"].ShouldBe("U0ANNA01");
    }

    [Test]
    public async Task A_method_outside_the_read_allow_list_is_refused_before_anything_is_sent()
    {
        await Should.ThrowAsync<InvalidOperationException>(() =>
            CreateClient().CallAsync(AccountId, Token, "chat.postMessage", new Dictionary<string, string>(), CancellationToken.None));

        _slack.Requests.ShouldBeEmpty();
        _pacer.Turns.ShouldBeEmpty();
    }

    [TestCase("xoxp-1111-2222-malformed-marker-3c4d\r\nX-Injected: 1")]
    [TestCase("xoxp-1111-2222-malformed-marker-3c4d\u0007")]
    [TestCase("xoxp-1111-2222-malformed\tmarker-3c4d")]
    [TestCase("")]
    public async Task A_malformed_token_is_refused_like_invalid_auth_without_a_request_or_an_exception(string token)
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(TeamId, "Example", UserId, "anna", "https://example.slack.com/"));

        var result = await CreateClient().AuthTestAsync(AccountId, token, CancellationToken.None);

        result.Kind.ShouldBe(SlackCallKind.SignInRequired);
        _slack.Requests.ShouldBeEmpty();
        _pacer.Turns.ShouldBeEmpty();
        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain("malformed");
        logged.ShouldNotContain("marker-3c4d");
    }

    [Test]
    public async Task An_unknown_error_is_logged_as_other_and_the_log_shows_neither_token_nor_text()
    {
        _slack.Enqueue(SlackApiMethods.SearchMessages, FakeSlackAnswer.Error(UnknownErrorMarker));

        await CreateClient().SearchMessagesAsync(AccountId, Token, TextMarker, 1, 100, CancellationToken.None);

        _logs.Messages.ShouldContain(message => message.Contains("other", StringComparison.Ordinal));
        LogShowsNoSecret();
    }

    private SlackApiClient CreateClient(HttpMessageHandler? handler = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler ?? _slack, disposeHandler: false));
        return new SlackApiClient(factory, _pacer, new CapturingLogger<SlackApiClient>(_logs));
    }

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { Token, TextMarker, UnknownErrorMarker })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
