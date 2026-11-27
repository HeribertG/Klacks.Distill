// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class SlackAccountsApiTests
{
    private const string SlackAccountsPath = "/api/slack-accounts";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string NewToken = "xoxp-3333-4444-new-token-marker-1a2b";
    private const string OtherTeamId = "T0OTHER1";
    private const string OtherUserId = "U0OTHER1";
    private const string JsonMediaType = "application/json";
    private const int TooLongTokenLength = 801;
    private const int TooLongNameLength = 201;
    private const int ParallelCreates = 8;

    private FakeSlackTokenVerifier _verifier = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier = new FakeSlackTokenVerifier();
        _factory = new DistillApiFactory(services => services.AddSingleton<ISlackTokenVerifier>(_verifier));
        _client = await _factory.CreateSignedInClientAsync();
    }

    [OneTimeTearDown]
    public void OneTimeTearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier.Result = SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity);
        _verifier.ResultFor = null;
    }

    [Test]
    public async Task A_valid_token_creates_a_slack_account_that_the_list_shows_without_the_token()
    {
        var response = await CreateAsync(new { userToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Token);
        var body = JsonDocument.Parse(text).RootElement;
        var accountId = body.GetProperty("accountId").GetGuid();
        body.GetProperty("workspaceName").GetString().ShouldBe("Example Team");
        body.GetProperty("workspaceDomain").GetString().ShouldBe("example.slack.com");
        body.GetProperty("slackUserName").GetString().ShouldBe("anna");

        var listText = await _client.GetStringAsync(SourceAccountsPath);
        listText.ShouldNotContain(Token);
        var listed = JsonDocument.Parse(listText).RootElement.EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(accountId);
        listed.GetProperty("kind").GetString().ShouldBe("Slack");
        listed.GetProperty("authKind").GetString().ShouldBe("SlackUserToken");
        listed.GetProperty("processingMode").GetString().ShouldBe("Distill");
        listed.GetProperty("aiAllowed").GetBoolean().ShouldBeTrue();
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeTrue();
        listed.GetProperty("includeBotMessages").GetBoolean().ShouldBeTrue();
        listed.GetProperty("host").GetString().ShouldBe("example.slack.com");
        listed.GetProperty("userName").GetString().ShouldBe("anna");
        listed.GetProperty("folder").GetString().ShouldBeEmpty();
        listed.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
    }

    private static IEnumerable<TestCaseData> MalformedBodies()
    {
        yield return new TestCaseData("{\"userToken\":\"xoxb-1111-bot-token\"}");
        yield return new TestCaseData("{\"userToken\":\"xoxe-1111-refresh\"}");
        yield return new TestCaseData("{\"userToken\":\"xapp-1-app-token\"}");
        yield return new TestCaseData("{\"userToken\":\"\"}");
        yield return new TestCaseData("{\"userToken\":\"   \"}");
        yield return new TestCaseData("{\"userToken\":\"xoxp-has space inside\"}");
        yield return new TestCaseData("{\"userToken\":\"xoxp-1111\\nline-break\"}");
        yield return new TestCaseData("{\"userToken\":\"xoxp-1111-trailing-break\\n\"}");
        yield return new TestCaseData("{\"userToken\":\"xoxp-1111\\tTab\"}");
        yield return new TestCaseData("{\"userToken\":\"xoxp-" + new string('a', TooLongTokenLength) + "\"}");
        yield return new TestCaseData("{\"displayName\":\"" + new string('n', TooLongNameLength) + "\",\"userToken\":\"" + Token + "\"}");
        yield return new TestCaseData("{}");
    }

    [TestCaseSource(nameof(MalformedBodies))]
    public async Task A_malformed_token_is_a_bad_request_and_nothing_is_sent_to_slack(string body)
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(SlackAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Missing_scopes_are_a_precondition_failure_that_names_them()
    {
        _verifier.Result = SlackTokenCheck.Missing(["search:read", "users:read"]);

        var response = await CreateAsync(new { userToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var scopes = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("missingScopes");
        scopes.EnumerateArray().Select(scope => scope.GetString()).ShouldBe(["search:read", "users:read"]);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_account_created_as_notify_only_is_stored_and_listed_in_that_mode_from_the_start()
    {
        var response = await CreateAsync(new { userToken = Token, processingMode = "NotifyOnly", notifyPreviewEnabled = false });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var listed = JsonDocument.Parse(await _client.GetStringAsync(SourceAccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("processingMode").GetString().ShouldBe("NotifyOnly");
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.SingleAsync();
        stored.ProcessingMode.ShouldBe(Klacks.Distill.Api.Domain.Enums.SourceProcessingMode.NotifyOnly);
        stored.NotifyPreviewEnabled.ShouldBeFalse();
    }

    [Test]
    public async Task An_account_created_without_bot_messages_is_stored_and_listed_with_the_switch_off()
    {
        var response = await CreateAsync(new { userToken = Token, includeBotMessages = false });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var listed = JsonDocument.Parse(await _client.GetStringAsync(SourceAccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("includeBotMessages").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).IncludeBotMessages.ShouldBeFalse();
    }

    [TestCase("\"Bogus-switch-marker\"")]
    [TestCase("1")]
    [TestCase("null")]
    public async Task A_malformed_bot_switch_is_refused_without_echo_and_without_asking_slack(string value)
    {
        var body = $"{{\"userToken\":\"{Token}\",\"includeBotMessages\":{value}}}";
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(SlackAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("Bogus");
        text.ShouldNotContain(Token);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_account_created_with_distill_or_without_a_mode_is_distilled()
    {
        (await CreateAsync(new { userToken = Token, processingMode = "Distill" })).StatusCode.ShouldBe(HttpStatusCode.Created);

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).ProcessingMode.ShouldBe(Klacks.Distill.Api.Domain.Enums.SourceProcessingMode.Distill);
    }

    [TestCase("\"Bogus-mode-marker\"")]
    [TestCase("7")]
    [TestCase("\"7\"")]
    [TestCase("-1")]
    public async Task An_unknown_processing_mode_is_refused_without_echo_and_without_asking_slack(string mode)
    {
        var body = $"{{\"userToken\":\"{Token}\",\"processingMode\":{mode}}}";
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(SlackAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("Bogus");
        text.ShouldNotContain(Token);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_refused_token_a_rate_limit_and_an_unusable_slack_have_their_status_codes()
    {
        _verifier.Result = SlackTokenCheck.Refused();
        (await CreateAsync(new { userToken = Token })).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);

        _verifier.Result = SlackTokenCheck.Limited(120);
        var limited = await CreateAsync(new { userToken = Token });
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(120));

        _verifier.Result = SlackTokenCheck.Unavailable();
        (await CreateAsync(new { userToken = Token })).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Parallel_creates_for_the_same_workspace_and_user_store_exactly_one_account()
    {
        var responses = await Task.WhenAll(Enumerable.Range(0, ParallelCreates).Select(_ => CreateAsync(new { userToken = Token })));

        responses.Count(response => response.StatusCode == HttpStatusCode.Created).ShouldBe(1);
        responses.Count(response => response.StatusCode == HttpStatusCode.UnprocessableEntity).ShouldBe(ParallelCreates - 1);
        (await CountAccountsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_token_renewal_answers_by_status_and_keeps_the_account()
    {
        var accountId = await CreateAccountAsync();

        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await RenewAsync(Guid.NewGuid(), NewToken)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        _verifier.Result = SlackTokenCheck.Valid(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = OtherTeamId });
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        _verifier.Result = SlackTokenCheck.Refused();
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);

        _verifier.Result = SlackTokenCheck.Missing(["users:read"]);
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);

        var badRequest = await _client.PutAsync(
            $"{SlackAccountsPath}/{accountId}/token", new StringContent("{\"userToken\":\"xoxb-bot\"}", Encoding.UTF8, JsonMediaType));
        badRequest.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CountAccountsAsync()).ShouldBe(1);
    }

    private static IEnumerable<TestCaseData> OtherIdentities()
    {
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { TeamId = OtherTeamId }).SetName("{m}(another workspace)");
        yield return new TestCaseData(FakeSlackTokenVerifier.DefaultIdentity with { UserId = OtherUserId }).SetName("{m}(another user)");
    }

    [TestCaseSource(nameof(OtherIdentities))]
    public async Task A_renewal_with_a_token_of_another_identity_changes_nothing_and_names_no_id(SlackIdentity identity)
    {
        var accountId = await CreateAccountAsync();
        var storedBefore = await ReadSecretAsync(accountId);
        _verifier.Result = SlackTokenCheck.Valid(identity);
        _factory.Logs.Clear();

        var response = await RenewAsync(accountId, NewToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(OtherTeamId);
        text.ShouldNotContain(OtherUserId);
        var logText = string.Join("\n", _factory.Logs.AllText);
        logText.ShouldNotContain(OtherTeamId);
        logText.ShouldNotContain(OtherUserId);
        (await ReadSecretAsync(accountId)).ShouldBe(storedBefore);
    }

    [Test]
    public async Task A_mail_account_cannot_get_a_slack_token()
    {
        var mail = await _client.PostAsJsonAsync(
            SourceAccountsPath, new { displayName = "Mail", host = "imap.example.test", port = 993, useSsl = true, userName = "u", password = "p" });
        var mailId = Guid.Parse((await mail.Content.ReadAsStringAsync()).Trim('"'));

        (await RenewAsync(mailId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _verifier.VerifiedTokens.ShouldNotContain(NewToken);
    }

    [Test]
    public async Task A_write_without_the_request_guard_header_is_refused_before_slack_is_asked()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await unguarded.PostAsJsonAsync(SlackAccountsPath, new { userToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unguarded.DefaultRequestHeaders.Contains(RequestGuardHeaders.RequiredHeaderName).ShouldBeFalse();
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_connection_test_of_a_slack_account_checks_the_token_and_flags_a_refused_one()
    {
        var accountId = await CreateAccountAsync();

        var connected = JsonDocument.Parse(await (await _client.PostAsync($"{SourceAccountsPath}/{accountId}/test", null)).Content.ReadAsStringAsync()).RootElement;
        connected.GetProperty("ok").GetBoolean().ShouldBeTrue();
        connected.GetProperty("kind").GetString().ShouldBe("Connected");
        connected.GetProperty("messageCount").ValueKind.ShouldBe(JsonValueKind.Null);

        _verifier.Result = SlackTokenCheck.Refused();
        var refused = JsonDocument.Parse(await (await _client.PostAsync($"{SourceAccountsPath}/{accountId}/test", null)).Content.ReadAsStringAsync()).RootElement;
        refused.GetProperty("kind").GetString().ShouldBe("SignInRequired");
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).NeedsSignIn.ShouldBeTrue();
    }

    private Task<HttpResponseMessage> CreateAsync(object body) => _client.PostAsJsonAsync(SlackAccountsPath, body);

    private Task<HttpResponseMessage> RenewAsync(Guid accountId, string token) =>
        _client.PutAsJsonAsync($"{SlackAccountsPath}/{accountId}/token", new { userToken = token });

    private async Task<Guid> CreateAccountAsync()
    {
        var response = await CreateAsync(new { userToken = Token });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
    }

    private static async Task<int> CountAccountsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.CountAsync();
    }

    private static async Task<string> ReadSecretAsync(Guid accountId)
    {
        await using var context = TestDatabase.CreateContext();
        return (await context.SourceAccounts.SingleAsync(account => account.Id == accountId)).ProtectedSecret;
    }
}
