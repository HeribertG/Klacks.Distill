// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class DiscourseAccountsApiTests
{
    private const string BasePath = "/api/discourse-accounts";
    private const string StartPath = "/api/discourse-accounts/authorisations";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string Forum = "forum.example";
    private const string ClientId = "0123456789abcdef0123456789abcdef";
    private const string ProtectedKey = "protected-key-blob-marker";
    private const string JsonMediaType = "application/json";
    private const int TooLongForumLength = 301;
    private const int TooLongNameLength = 201;
    private const int RetryAfterSeconds = 120;
    private const int AbsurdRetryAfterSeconds = 1_000_000;

    private FakeDiscourseAuthorisation _authorisation = null!;
    private FakeDiscourseIdentityLookup _lookup = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _authorisation = new FakeDiscourseAuthorisation();
        _lookup = new FakeDiscourseIdentityLookup();
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<IDiscourseAuthorisation>(_authorisation);
            services.AddSingleton<IDiscourseIdentityLookup>(_lookup);
        });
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
        _authorisation.Reset();
    }

    [Test]
    public async Task A_started_authorisation_is_201_with_exactly_the_five_members()
    {
        var response = await StartAsync(new { forum = "https://Forum.Example/", displayName = "Arbeit", processingMode = "NotifyOnly" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["authorisationId", "userCode", "activationUrl", "expiresInSeconds", "pollIntervalSeconds"], ignoreOrder: true);
        body.GetProperty("authorisationId").GetGuid().ShouldBe(FakeDiscourseAuthorisation.AttemptId);
        body.GetProperty("userCode").GetString().ShouldBe("ABCD-2345");
        body.GetProperty("activationUrl").GetString().ShouldBe("https://forum.example/user-api-key/activate?request=abc12345");
        body.GetProperty("expiresInSeconds").GetInt32().ShouldBe(600);
        body.GetProperty("pollIntervalSeconds").GetInt32().ShouldBe(5);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Forum);
        call.Options.DisplayName.ShouldBe("Arbeit");
        call.Options.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    private static IEnumerable<TestCaseData> MalformedBodies()
    {
        yield return new TestCaseData("{}");
        yield return new TestCaseData("{\"forum\":\"\"}");
        yield return new TestCaseData("{\"forum\":\"" + new string('a', TooLongForumLength) + "\"}");
        yield return new TestCaseData("{\"forum\":\"" + Forum + "\",\"displayName\":\"" + new string('n', TooLongNameLength) + "\"}");
        yield return new TestCaseData("{\"forum\":\"" + Forum + "\",\"processingMode\":\"Bogus-mode-marker\"}");
        yield return new TestCaseData("{\"forum\":\"" + Forum + "\",\"processingMode\":7}");
        yield return new TestCaseData("{\"forum\":\"" + Forum + "\",\"iconKey\":\"no-such-icon\"}");
    }

    [TestCaseSource(nameof(MalformedBodies))]
    public async Task A_malformed_body_is_a_bad_request_and_nothing_is_started(string body)
    {
        var response = await _client.PostAsync(StartPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("Bogus");
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase("http://forum.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("forum.example:8443")]
    [TestCase("forum.example/forum")]
    public async Task A_forum_the_host_rule_refuses_is_a_bad_request_and_nothing_is_started(string forum)
    {
        var response = await StartAsync(new { forum });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_given_name_that_is_empty_after_cleaning_is_a_bad_request()
    {
        var response = await StartAsync(new { forum = Forum, displayName = char.ConvertFromUtf32(0x202E) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase(StartDiscourseAuthorisationResult.NotDiscourse, "notDiscourse")]
    [TestCase(StartDiscourseAuthorisationResult.NoDeviceCode, "noDeviceCode")]
    [TestCase(StartDiscourseAuthorisationResult.ScopeNotAllowed, "readScopeNotAllowed")]
    public async Task The_424_body_holds_only_a_fixed_reason_word(StartDiscourseAuthorisationResult result, string reason)
    {
        _authorisation.StartResult = new DiscourseAuthorisationStart(result);

        var response = await StartAsync(new { forum = Forum });

        response.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["reason"]);
        body.GetProperty("reason").GetString().ShouldBe(reason);
    }

    [Test]
    public async Task Three_pending_attempts_are_409_a_rate_limit_is_429_with_a_capped_retry_after_and_an_unusable_forum_is_502()
    {
        _authorisation.StartResult = new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.TooManyPending);
        (await StartAsync(new { forum = Forum })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _authorisation.StartResult = new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.RateLimited, RetryAfterSeconds: RetryAfterSeconds);
        var limited = await StartAsync(new { forum = Forum });
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(RetryAfterSeconds));

        _authorisation.StartResult = new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.RateLimited, RetryAfterSeconds: AbsurdRetryAfterSeconds);
        (await StartAsync(new { forum = Forum })).Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SecretRequestLimits.MaxRetryAfterSeconds));

        _authorisation.StartResult = new DiscourseAuthorisationStart(StartDiscourseAuthorisationResult.ServerUnavailable);
        (await StartAsync(new { forum = Forum })).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
    }

    [Test]
    public async Task A_renewal_starts_with_the_stored_host_and_client_id_and_answers_201()
    {
        var accountId = await SeedAccountAsync();

        var response = await _client.PostAsync($"{BasePath}/{accountId}/authorisations", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Forum);
        call.ClientId.ShouldBe(ClientId);
        call.RenewAccountId.ShouldBe(accountId);
    }

    [Test]
    public async Task A_renewal_of_an_unknown_account_is_404_and_of_another_kind_409()
    {
        (await _client.PostAsync($"{BasePath}/{Guid.NewGuid()}/authorisations", content: null)).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await using (var context = TestDatabase.CreateContext())
        {
            var mastodon = new SourceAccount
            {
                Id = Guid.NewGuid(), Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "M", Host = "social.example",
                Port = 443, UseSsl = true, UserName = "o", ProtectedSecret = "p", IsEnabled = true, ExternalUserId = "1",
            };
            context.SourceAccounts.Add(mastodon);
            await context.SaveChangesAsync();
            (await _client.PostAsync($"{BasePath}/{mastodon.Id}/authorisations", content: null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        _authorisation.Starts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_poll_that_creates_the_account_answers_created_with_the_account_forum_and_user_name()
    {
        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);

        var response = await PollAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(ProtectedKey);
        var body = JsonDocument.Parse(text).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["state", "accountId", "forum", "userName"], ignoreOrder: true);
        body.GetProperty("state").GetString().ShouldBe("created");
        body.GetProperty("forum").GetString().ShouldBe(Forum);
        body.GetProperty("userName").GetString().ShouldBe("owner");

        var listText = await _client.GetStringAsync(SourceAccountsPath);
        listText.ShouldNotContain(ProtectedKey);
        var listed = JsonDocument.Parse(listText).RootElement.EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(body.GetProperty("accountId").GetGuid());
        listed.GetProperty("kind").GetString().ShouldBe("Discourse");
        listed.GetProperty("authKind").GetString().ShouldBe("DiscourseUserApiKey");
        listed.GetProperty("processingMode").GetString().ShouldBe("Distill");
        listed.GetProperty("aiAllowed").GetBoolean().ShouldBeTrue();
        listed.GetProperty("host").GetString().ShouldBe(Forum);
        listed.GetProperty("userName").GetString().ShouldBe("owner");
        listed.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        _authorisation.Completed.ShouldBe([FakeDiscourseAuthorisation.AttemptId]);
    }

    [Test]
    public async Task A_second_poll_of_the_same_forum_user_answers_already_exists()
    {
        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);
        await PollAsync();

        var body = JsonDocument.Parse(await (await PollAsync()).Content.ReadAsStringAsync()).RootElement;

        body.GetProperty("state").GetString().ShouldBe("alreadyExists");
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["state"]);
    }

    [Test]
    public async Task A_renewal_poll_answers_renewed_with_the_account_id_and_a_foreign_user_wrong_account()
    {
        var accountId = await SeedAccountAsync();
        _authorisation.PollOutcome = AuthorisedOutcome(accountId);

        var renewed = JsonDocument.Parse(await (await PollAsync()).Content.ReadAsStringAsync()).RootElement;

        renewed.GetProperty("state").GetString().ShouldBe("renewed");
        renewed.GetProperty("accountId").GetGuid().ShouldBe(accountId);
        renewed.EnumerateObject().Select(property => property.Name).ShouldBe(["state", "accountId"], ignoreOrder: true);

        _authorisation.PollOutcome = AuthorisedOutcome(accountId, new DiscourseIdentity("99", "other"));
        var wrong = JsonDocument.Parse(await (await PollAsync()).Content.ReadAsStringAsync()).RootElement;
        wrong.GetProperty("state").GetString().ShouldBe("wrongAccount");
    }

    [TestCase(DiscourseAuthorisationState.Pending, "pending")]
    [TestCase(DiscourseAuthorisationState.Denied, "denied")]
    [TestCase(DiscourseAuthorisationState.Expired, "expired")]
    [TestCase(DiscourseAuthorisationState.ScopeNotAllowed, "scopeNotAllowed")]
    [TestCase(DiscourseAuthorisationState.Failed, "failed")]
    public async Task Each_other_state_is_its_word_alone(DiscourseAuthorisationState state, string word)
    {
        _authorisation.PollOutcome = new DiscoursePollOutcome(state);

        var response = await PollAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe($"{{\"state\":\"{word}\"}}");
    }

    [Test]
    public async Task A_rate_limited_poll_carries_retry_after_seconds()
    {
        _authorisation.PollOutcome = new DiscoursePollOutcome(DiscourseAuthorisationState.RateLimited, RetryAfterSeconds);

        var body = JsonDocument.Parse(await (await PollAsync()).Content.ReadAsStringAsync()).RootElement;

        body.GetProperty("state").GetString().ShouldBe("rateLimited");
        body.GetProperty("retryAfterSeconds").GetInt32().ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public async Task An_unknown_attempt_is_404_and_a_cancelled_one_stores_nothing()
    {
        _authorisation.PollOutcome = null;
        (await PollAsync()).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);
        _authorisation.CompleteResult = false;
        (await PollAsync()).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task Cancel_is_204_also_for_an_unknown_attempt_and_reaches_the_authorisation()
    {
        var id = Guid.NewGuid();

        var response = await _client.DeleteAsync($"{StartPath}/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        _authorisation.Cancelled.ShouldBe([id]);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);
        var id = Guid.NewGuid();

        (await anonymous.PostAsJsonAsync(StartPath, new { forum = Forum })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"{BasePath}/{id}/authorisations", content: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PostAsync($"{StartPath}/{id}/poll", content: null)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.DeleteAsync($"{StartPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _authorisation.Starts.ShouldBeEmpty();
        _authorisation.Cancelled.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_request_guard_header_it_is_403()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var id = Guid.NewGuid();

        (await unguarded.PostAsJsonAsync(StartPath, new { forum = Forum })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PostAsync($"{StartPath}/{id}/poll", content: null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{StartPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _authorisation.Starts.ShouldBeEmpty();
        _authorisation.Cancelled.ShouldBeEmpty();
    }

    [Test]
    public async Task A_json_body_of_another_media_type_is_415()
    {
        var response = await _client.PostAsync(StartPath, new StringContent("forum=x", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Test]
    public async Task No_answer_contains_the_device_code_nonce_key_or_user_name_of_a_failed_poll()
    {
        var texts = new List<string>
        {
            await (await StartAsync(new { forum = Forum })).Content.ReadAsStringAsync(),
        };
        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);
        texts.Add(await (await PollAsync()).Content.ReadAsStringAsync());
        _authorisation.PollOutcome = new DiscoursePollOutcome(DiscourseAuthorisationState.Failed);
        texts.Add(await (await PollAsync()).Content.ReadAsStringAsync());

        var all = string.Join("\n", texts);
        all.ShouldNotContain(ProtectedKey);
        all.ShouldNotContain(ClientId);
        all.ShouldNotContain("deviceCode", Case.Insensitive);
        all.ShouldNotContain("nonce", Case.Insensitive);
    }

    private static DiscoursePollOutcome AuthorisedOutcome(Guid? renewAccountId, DiscourseIdentity? identity = null) => new(
        DiscourseAuthorisationState.Pending,
        Authorised: new DiscourseAuthorisedAttempt(
            FakeDiscourseAuthorisation.AttemptId, Forum, ClientId, "Forum Title", ProtectedKey, identity ?? new DiscourseIdentity("7", "owner"),
            new DiscourseAuthorisationOptions(null, SourceProcessingMode.Distill, true, null), renewAccountId));

    private async Task<Guid> SeedAccountAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, DisplayName = "Mine", Host = Forum,
            Port = 443, UseSsl = true, UserName = "owner", ProtectedSecret = "old-protected-secret", Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = "7", ExternalTeamId = ClientId,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private Task<HttpResponseMessage> StartAsync(object body) => _client.PostAsJsonAsync(StartPath, body);

    private Task<HttpResponseMessage> PollAsync() =>
        _client.PostAsync($"{StartPath}/{FakeDiscourseAuthorisation.AttemptId}/poll", content: null);
}
