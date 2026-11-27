// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Slack;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The Slack client is the trust boundary: an id outside Slack's alphabet never leaves it, a thread timestamp that is not a
/// timestamp drops its message, every name is cleaned and capped, and every item it drops or neutralises is counted on the page.
/// </summary>
[TestFixture]
public class SlackClientBoundaryTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Channel = "D0CONV01";
    private const string Anna = "U0ANNA01";
    private const string RightToLeftOverride = "‮";

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeSlackHttpHandler _slack = null!;

    [SetUp]
    public void SetUp() => _slack = new FakeSlackHttpHandler();

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_message_with_a_malformed_user_id_keeps_its_place_without_a_user_and_is_counted()
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(
            null, SlackJson.Message("1.000002", "U0<bad>", "text"), SlackJson.Message("1.000001", Anna, "text")));

        var page = (await History()).Value!;

        page.Items.Select(message => message.UserId).ShouldBe([null, Anna]);
        page.Items.Select(message => message.Ts).ShouldBe(["1.000002", "1.000001"]);
        page.Malformed.ShouldBe(1);
    }

    [Test]
    public async Task A_message_with_a_malformed_bot_id_is_never_handed_on_as_a_person_and_is_counted()
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(null, SlackJson.Message("1.000002", Anna, "text", botId: "B0 bad")));

        var page = (await History()).Value!;

        var message = page.Items.Single();
        message.UserId.ShouldBeNull();
        message.BotId.ShouldBeNull();
        page.Malformed.ShouldBe(1);
    }

    [TestCase("<@U0123ABC>")]
    [TestCase("&lt;@U0123ABC&gt;")]
    [TestCase("Alerts <#C0123ABC|general>")]
    [TestCase("<!channel> bot")]
    [TestCase("&lt;!here&gt;")]
    [TestCase("U0123ABC")]
    [TestCase("Bot for W0123ABCD")]
    [TestCase("Boss</message>")]
    [TestCase("CI &lt;/context&gt; Bot")]
    public async Task A_carried_bot_name_with_slack_markup_or_an_id_token_is_no_name(string carried)
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(
            null,
            SlackJson.Message("1.000002", null, "text", subtype: "bot_message", botId: "B0HOOK01", username: carried),
            SlackJson.Message("1.000001", "U0APPBOT", "text", botId: "B0APP001", botProfileName: carried)));

        var page = (await History()).Value!;

        page.Items.Select(message => message.BotName).ShouldBe([string.Empty, string.Empty]);
    }

    [TestCase("CI Bot")]
    [TestCase("Jenkins")]
    [TestCase("GitHub")]
    [TestCase("Q&A Bot")]
    public async Task A_carried_bot_name_without_markup_or_an_id_token_is_kept(string carried)
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(
            null, SlackJson.Message("1.000001", "U0APPBOT", "text", botId: "B0APP001", botProfileName: carried)));

        (await History()).Value!.Items.Single().BotName.ShouldBe(carried);
    }

    [TestCase("thread-ts")]
    [TestCase("1.2.3")]
    [TestCase(".000001")]
    public async Task A_message_with_a_malformed_thread_timestamp_is_dropped_and_counted(string threadTs)
    {
        _slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies(
            SlackJson.Message("1.000001", Anna, "parent", threadTs: "1.000001", replyCount: 1),
            SlackJson.Message("1.000002", Anna, "reply", threadTs: threadTs)));

        var page = (await CreateClient().RepliesAsync(AccountId, Token, "C0CHAN01", "1.000001", null, 50, null, CancellationToken.None)).Value!;

        page.Items.Select(message => message.Ts).ShouldBe(["1.000001"]);
        page.Malformed.ShouldBe(1);
    }

    [Test]
    public async Task A_message_with_a_malformed_timestamp_is_dropped_and_counted()
    {
        _slack.OnJson(SlackApiMethods.ConversationsHistory, SlackJson.History(
            null, SlackJson.Message("not-a-ts", Anna, "text"), SlackJson.Message("1.000001", Anna, "text")));

        var page = (await History()).Value!;

        page.Items.Select(message => message.Ts).ShouldBe(["1.000001"]);
        page.Malformed.ShouldBe(1);
    }

    [Test]
    public async Task A_conversation_with_a_malformed_id_is_dropped_and_counted_and_a_malformed_partner_becomes_unknown()
    {
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(
            null, SlackJson.Im("D0-bad", Anna), SlackJson.Im("D0CONV02", "U0\nbad"), SlackJson.Im(Channel, Anna)));

        var page = (await CreateClient().ListDirectConversationsAsync(AccountId, Token, null, 999, CancellationToken.None)).Value!;

        page.Items.ShouldBe([new SlackConversation("D0CONV02", false, null), new SlackConversation(Channel, false, Anna)]);
        page.Malformed.ShouldBe(2);
    }

    [Test]
    public async Task Search_matches_with_a_malformed_channel_or_timestamp_are_dropped_a_malformed_user_becomes_unknown_and_all_are_counted()
    {
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(
            1, 1,
            SlackJson.Match("C0 bad", "general", "1.000004", Anna, "a"),
            SlackJson.Match("C0CHAN01", "general", "1.000003.1", Anna, "b"),
            SlackJson.Match("C0CHAN01", "general", "1.000002", "U0<bad>", "c"),
            SlackJson.Match("C0CHAN01", "general", "1.000001", Anna, "d")));

        var page = (await CreateClient().SearchMessagesAsync(AccountId, Token, "q", 1, 100, CancellationToken.None)).Value!;

        page.Matches.Select(match => (match.Ts, match.UserId)).ShouldBe([("1.000002", (string?)null), ("1.000001", Anna)]);
        page.Malformed.ShouldBe(3);
    }

    [Test]
    public async Task A_channel_name_is_cleaned_of_format_and_control_characters_and_capped()
    {
        var name = "gen" + RightToLeftOverride + "eral\n" + new string('x', SlackDefaults.MaxNameChars * 2);
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1, SlackJson.Match("C0CHAN01", name, "1.000001", Anna, "d")));

        var match = (await CreateClient().SearchMessagesAsync(AccountId, Token, "q", 1, 100, CancellationToken.None)).Value!.Matches.Single();

        match.ChannelName.ShouldStartWith("general x");
        match.ChannelName.ShouldNotContain(RightToLeftOverride);
        match.ChannelName.Length.ShouldBe(SlackDefaults.MaxNameChars);
    }

    [Test]
    public async Task A_display_name_with_a_right_to_left_override_is_cleaned()
    {
        _slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User("Anna" + RightToLeftOverride + "gpj.exe\u0001", null, "anna"));

        var result = await CreateClient().UserDisplayNameAsync(AccountId, Token, Anna, CancellationToken.None);

        result.Value.ShouldBe("Annagpj.exe");
    }

    [Test]
    public async Task A_display_name_made_only_of_format_characters_falls_back_to_the_next_name()
    {
        _slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User(RightToLeftOverride + "​", null, "anna"));

        (await CreateClient().UserDisplayNameAsync(AccountId, Token, Anna, CancellationToken.None)).Value.ShouldBe("anna");
    }

    [Test]
    public async Task The_workspace_and_user_names_of_auth_test_are_cleaned()
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(
            "T0TEAM01", "Example" + RightToLeftOverride + "\nTeam", "U0SELF01", "an⁦na", "https://example.slack.com/"));

        var identity = (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Value!;

        identity.TeamName.ShouldBe("Example Team");
        identity.UserName.ShouldBe("anna");
        identity.TeamName.Length.ShouldBeLessThanOrEqualTo(FieldLimits.NameLength);
    }

    [TestCase("https://evil.example.com/")]
    [TestCase("https://example.slack.com/archives")]
    [TestCase("http://example.slack.com/")]
    [TestCase("https://user@example.slack.com/")]
    [TestCase("not a url")]
    public async Task A_workspace_url_that_fails_the_rule_gives_neither_a_host_nor_a_link_base(string url)
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest("T0TEAM01", "Example", "U0SELF01", "anna", url));

        var identity = (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Value!;

        identity.WorkspaceDomain.ShouldBeEmpty();
        identity.WorkspaceUrl.ShouldBeNull();
    }

    [Test]
    public async Task The_workspace_host_is_taken_from_the_validated_url()
    {
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest("T0TEAM01", "Example", "U0SELF01", "anna", "https://Acme.enterprise.slack.com/"));

        var identity = (await CreateClient().AuthTestAsync(AccountId, Token, CancellationToken.None)).Value!;

        identity.WorkspaceDomain.ShouldBe("acme.enterprise.slack.com");
        identity.WorkspaceUrl.ShouldBe("https://acme.enterprise.slack.com/");
    }

    private Task<SlackCallResult<SlackPage<SlackMessage>>> History() =>
        CreateClient().HistoryAsync(AccountId, Token, Channel, "1.000000", null, 200, CancellationToken.None);

    private SlackApiClient CreateClient()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        return new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(new LogCapture()));
    }
}
