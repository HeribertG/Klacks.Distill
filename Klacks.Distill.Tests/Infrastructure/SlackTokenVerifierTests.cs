// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Slack;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackTokenVerifierTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string TokenMarker = "token-marker-5f6a";
    private const string TeamId = "T0TEAM01";
    private const string UserId = "U0SELF01";
    private const int TooLongTokenLength = 801;
    private const string AuthTestWithoutTeamId =
        "{\"ok\":true,\"url\":\"https://example.slack.com/\",\"team\":\"Example Team\",\"user\":\"anna\",\"user_id\":\"U0SELF01\"}";
    private const string AuthTestWithoutUserId =
        "{\"ok\":true,\"url\":\"https://example.slack.com/\",\"team\":\"Example Team\",\"user\":\"anna\",\"team_id\":\"T0TEAM01\"}";

    private FakeSlackHttpHandler _slack = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _slack = new FakeSlackHttpHandler();
        _logs = new LogCapture();
        _slack.OnJson(SlackApiMethods.AuthTest, SlackJson.AuthTest(TeamId, "Example Team", UserId, "anna", "https://example.slack.com/"));
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im("D0CONV01", "U0ANNA01")));
        _slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        _slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User("Anna", "Anna Muster", "anna"));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_token_with_every_scope_is_valid_and_gives_its_identity_after_one_probe_per_family()
    {
        var check = await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.Valid);
        check.Identity!.TeamId.ShouldBe(TeamId);
        check.Identity.UserId.ShouldBe(UserId);
        check.Identity.WorkspaceDomain.ShouldBe("example.slack.com");
        _slack.Requests.Select(request => request.Method).ShouldBe(
            [SlackApiMethods.AuthTest, SlackApiMethods.UsersConversations, SlackApiMethods.SearchMessages, SlackApiMethods.UsersInfo]);
        _slack.RequestsFor(SlackApiMethods.UsersConversations).Single().Form["limit"].ShouldBe("1");
        _slack.RequestsFor(SlackApiMethods.SearchMessages).Single().Form["query"].ShouldBe($"<@{UserId}>");
        _slack.RequestsFor(SlackApiMethods.SearchMessages).Single().Form["count"].ShouldBe("1");
        _slack.RequestsFor(SlackApiMethods.UsersInfo).Single().Form["user"].ShouldBe(UserId);
    }

    [TestCase("invalid_auth")]
    [TestCase("token_revoked")]
    [TestCase("account_inactive")]
    public async Task A_refused_token_is_reported_after_auth_test_alone(string error)
    {
        _slack.Enqueue(SlackApiMethods.AuthTest, FakeSlackAnswer.Error(error));

        var check = await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.Refused);
        _slack.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task Missing_scopes_are_named_by_distills_own_method_map()
    {
        _slack.Enqueue(SlackApiMethods.SearchMessages, FakeSlackAnswer.Error("missing_scope"));
        _slack.Enqueue(SlackApiMethods.UsersInfo, FakeSlackAnswer.Error("missing_scope"));

        var check = await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.MissingScopes);
        check.MissingScopes.ShouldBe(["search:read", "users:read"]);
        check.Identity.ShouldBeNull();
    }

    [Test]
    public async Task A_missing_conversation_scope_names_both_read_scopes()
    {
        _slack.Enqueue(SlackApiMethods.UsersConversations, FakeSlackAnswer.Error("missing_scope"));

        (await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None)).MissingScopes.ShouldBe(["im:read", "mpim:read"]);
    }

    [Test]
    public async Task A_search_restricted_by_the_enterprise_does_not_refuse_the_token()
    {
        _slack.Enqueue(SlackApiMethods.SearchMessages, FakeSlackAnswer.Error("enterprise_is_restricted"));

        (await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None)).Kind.ShouldBe(SlackTokenCheckKind.Valid);
    }

    [Test]
    public async Task A_rate_limit_is_reported_with_its_seconds()
    {
        _slack.Enqueue(SlackApiMethods.AuthTest, FakeSlackAnswer.RateLimited(120));

        var check = await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.RateLimited);
        check.RetryAfterSeconds.ShouldBe(120);
    }

    [Test]
    public async Task A_server_error_or_an_unknown_probe_error_means_slack_is_unavailable()
    {
        _slack.Enqueue(SlackApiMethods.AuthTest, new FakeSlackAnswer(HttpStatusCode.BadGateway, string.Empty));
        (await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None)).Kind.ShouldBe(SlackTokenCheckKind.Unavailable);

        _slack.Enqueue(SlackApiMethods.UsersConversations, FakeSlackAnswer.Error("fatal_error"));
        (await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None)).Kind.ShouldBe(SlackTokenCheckKind.Unavailable);
    }

    [TestCase(AuthTestWithoutTeamId)]
    [TestCase(AuthTestWithoutUserId)]
    public async Task An_identity_without_team_id_or_user_id_is_never_valid_and_stops_after_auth_test(string answer)
    {
        _slack.Enqueue(SlackApiMethods.AuthTest, FakeSlackAnswer.Json(answer));

        var check = await CreateVerifier().VerifyAsync(Guid.Empty, Token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.Unavailable);
        check.Identity.ShouldBeNull();
        _slack.Requests.Count.ShouldBe(1);
    }

    private static IEnumerable<TestCaseData> MalformedTokens()
    {
        yield return new TestCaseData("xoxp-1111\n" + TokenMarker).SetName("{m}(line feed inside)");
        yield return new TestCaseData("xoxp-1111-" + TokenMarker + "\n").SetName("{m}(trailing line feed)");
        yield return new TestCaseData("xoxp-1111\r" + TokenMarker).SetName("{m}(carriage return)");
        yield return new TestCaseData("xoxp-1111\u0001" + TokenMarker).SetName("{m}(control character)");
        yield return new TestCaseData("xoxp-1111 " + TokenMarker).SetName("{m}(space inside)");
        yield return new TestCaseData("xoxb-1111-" + TokenMarker).SetName("{m}(bot token)");
        yield return new TestCaseData(string.Empty).SetName("{m}(empty)");
        yield return new TestCaseData("xoxp-" + TokenMarker + new string('a', TooLongTokenLength)).SetName("{m}(too long)");
    }

    [TestCaseSource(nameof(MalformedTokens))]
    public async Task A_token_that_is_not_a_well_formed_user_token_is_refused_without_any_call(string token)
    {
        var check = await CreateVerifier().VerifyAsync(Guid.Empty, token, CancellationToken.None);

        check.Kind.ShouldBe(SlackTokenCheckKind.Refused);
        _slack.Requests.ShouldBeEmpty();
        string.Join("\n", _logs.AllText).ShouldNotContain(TokenMarker);
    }

    private SlackTokenVerifier CreateVerifier()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        return new SlackTokenVerifier(
            new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(_logs)));
    }
}
