// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class MisskeyAccountsApiTests
{
    private const string BasePath = "/api/misskey-accounts";
    private const string StartPath = "/api/misskey-accounts/authorisations";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string Server = "misskey.example";
    private const string UserId = "9z0aaaaaaa";
    private const string ProtectedToken = "protected-token-blob-marker";
    private const string JsonMediaType = "application/json";
    private const int TooLongServerLength = 301;
    private const int TooLongNameLength = 201;
    private const int RetryAfterSeconds = 120;
    private const int AbsurdRetryAfterSeconds = 1_000_000;

    private FakeMisskeyAuthorisation _authorisation = null!;
    private FakeMisskeyTokenProbe _probe = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _authorisation = new FakeMisskeyAuthorisation();
        _probe = new FakeMisskeyTokenProbe();
        _factory = new DistillApiFactory(services =>
        {
            services.AddSingleton<IMisskeyAuthorisation>(_authorisation);
            services.AddSingleton<IMisskeyTokenProbe>(_probe);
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
    public async Task A_started_authorisation_is_201_with_exactly_the_four_members()
    {
        var response = await StartAsync(new { server = "https://Misskey.Example/", displayName = "Arbeit", processingMode = "NotifyOnly" });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["authorisationId", "authorizeUrl", "expiresInSeconds", "pollIntervalSeconds"], ignoreOrder: true);
        body.GetProperty("authorisationId").GetGuid().ShouldBe(FakeMisskeyAuthorisation.AttemptId);
        body.GetProperty("authorizeUrl").GetString().ShouldStartWith("https://misskey.example/miauth/");
        body.GetProperty("expiresInSeconds").GetInt32().ShouldBe(600);
        body.GetProperty("pollIntervalSeconds").GetInt32().ShouldBe(5);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Server);
        call.Options.DisplayName.ShouldBe("Arbeit");
        call.Options.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
    }

    private static IEnumerable<TestCaseData> MalformedBodies()
    {
        yield return new TestCaseData("{}");
        yield return new TestCaseData("{\"server\":\"\"}");
        yield return new TestCaseData("{\"server\":\"" + new string('a', TooLongServerLength) + "\"}");
        yield return new TestCaseData("{\"server\":\"" + Server + "\",\"displayName\":\"" + new string('n', TooLongNameLength) + "\"}");
        yield return new TestCaseData("{\"server\":\"" + Server + "\",\"processingMode\":\"Bogus-mode-marker\"}");
        yield return new TestCaseData("{\"server\":\"" + Server + "\",\"processingMode\":7}");
        yield return new TestCaseData("{\"server\":\"" + Server + "\",\"iconKey\":\"no-such-icon\"}");
    }

    [TestCaseSource(nameof(MalformedBodies))]
    public async Task A_malformed_body_is_a_bad_request_and_nothing_is_started(string body)
    {
        var response = await _client.PostAsync(StartPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain("Bogus");
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase("http://misskey.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("misskey.example:8443")]
    [TestCase("misskey.example/misskey")]
    public async Task A_server_the_host_rule_refuses_is_a_bad_request_and_nothing_is_started(string server)
    {
        var response = await StartAsync(new { server });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [Test]
    public async Task A_given_name_that_is_empty_after_cleaning_is_a_bad_request()
    {
        var response = await StartAsync(new { server = Server, displayName = char.ConvertFromUtf32(0x202E) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _authorisation.Starts.ShouldBeEmpty();
    }

    [TestCase(StartMisskeyAuthorisationResult.NotMisskey, "notMisskey")]
    [TestCase(StartMisskeyAuthorisationResult.TooOld, "tooOld")]
    public async Task The_424_body_holds_only_a_fixed_reason_word(StartMisskeyAuthorisationResult result, string reason)
    {
        _authorisation.StartResult = new MisskeyAuthorisationStart(result);

        var response = await StartAsync(new { server = Server });

        response.StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["reason"]);
        body.GetProperty("reason").GetString().ShouldBe(reason);
    }

    [Test]
    public async Task Three_pending_attempts_are_409_a_rate_limit_is_429_with_a_capped_retry_after_and_an_unusable_server_is_502()
    {
        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.TooManyPending);
        (await StartAsync(new { server = Server })).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.RateLimited, RetryAfterSeconds: RetryAfterSeconds);
        var limited = await StartAsync(new { server = Server });
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(RetryAfterSeconds));

        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.RateLimited, RetryAfterSeconds: AbsurdRetryAfterSeconds);
        (await StartAsync(new { server = Server })).Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SecretRequestLimits.MaxRetryAfterSeconds));

        _authorisation.StartResult = new MisskeyAuthorisationStart(StartMisskeyAuthorisationResult.ServerUnavailable);
        (await StartAsync(new { server = Server })).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
    }

    [Test]
    public async Task A_renewal_starts_with_the_stored_host_and_answers_201()
    {
        var accountId = await SeedAccountAsync();

        var response = await _client.PostAsync($"{BasePath}/{accountId}/authorisations", content: null);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var call = _authorisation.Starts.Single();
        call.Host.ShouldBe(Server);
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
    public async Task A_poll_that_creates_the_account_answers_created_with_the_account_server_and_user_name()
    {
        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);

        var response = await PollAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(ProtectedToken);
        var body = JsonDocument.Parse(text).RootElement;
        body.EnumerateObject().Select(property => property.Name).ShouldBe(["state", "accountId", "server", "userName"], ignoreOrder: true);
        body.GetProperty("state").GetString().ShouldBe("created");
        body.GetProperty("server").GetString().ShouldBe(Server);
        body.GetProperty("userName").GetString().ShouldBe("owner");

        var listText = await _client.GetStringAsync(SourceAccountsPath);
        listText.ShouldNotContain(ProtectedToken);
        var listed = JsonDocument.Parse(listText).RootElement.EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(body.GetProperty("accountId").GetGuid());
        listed.GetProperty("kind").GetString().ShouldBe("Misskey");
        listed.GetProperty("authKind").GetString().ShouldBe("MisskeyToken");
        listed.GetProperty("processingMode").GetString().ShouldBe("Distill");
        listed.GetProperty("aiAllowed").GetBoolean().ShouldBeTrue();
        listed.GetProperty("host").GetString().ShouldBe(Server);
        listed.GetProperty("userName").GetString().ShouldBe("owner");
        listed.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
        _authorisation.Completed.ShouldBe([FakeMisskeyAuthorisation.AttemptId]);
    }

    [Test]
    public async Task A_second_poll_of_the_same_user_answers_already_exists()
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

        _authorisation.PollOutcome = AuthorisedOutcome(accountId, new MisskeyIdentity("9y0bbbbbbb", "other"));
        var wrong = JsonDocument.Parse(await (await PollAsync()).Content.ReadAsStringAsync()).RootElement;
        wrong.GetProperty("state").GetString().ShouldBe("wrongAccount");
    }

    [TestCase(MisskeyAuthorisationState.Pending, "pending")]
    [TestCase(MisskeyAuthorisationState.Expired, "expired")]
    [TestCase(MisskeyAuthorisationState.MissingPermission, "missingPermission")]
    [TestCase(MisskeyAuthorisationState.Failed, "failed")]
    public async Task Each_other_state_is_its_word_alone(MisskeyAuthorisationState state, string word)
    {
        _authorisation.PollOutcome = new MisskeyPollOutcome(state);

        var response = await PollAsync();

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe($"{{\"state\":\"{word}\"}}");
    }

    [Test]
    public async Task A_rate_limited_poll_carries_retry_after_seconds()
    {
        _authorisation.PollOutcome = new MisskeyPollOutcome(MisskeyAuthorisationState.RateLimited, RetryAfterSeconds);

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

        (await anonymous.PostAsJsonAsync(StartPath, new { server = Server })).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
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

        (await unguarded.PostAsJsonAsync(StartPath, new { server = Server })).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.PostAsync($"{StartPath}/{id}/poll", content: null)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await unguarded.DeleteAsync($"{StartPath}/{id}")).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _authorisation.Starts.ShouldBeEmpty();
        _authorisation.Cancelled.ShouldBeEmpty();
    }

    [Test]
    public async Task A_json_body_of_another_media_type_is_415()
    {
        var response = await _client.PostAsync(StartPath, new StringContent("server=x", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
    }

    [Test]
    public async Task No_answer_contains_the_token_or_the_session_except_the_authorize_url_of_start()
    {
        var start = await (await StartAsync(new { server = Server })).Content.ReadAsStringAsync();
        _authorisation.PollOutcome = AuthorisedOutcome(renewAccountId: null);
        var created = await (await PollAsync()).Content.ReadAsStringAsync();
        _authorisation.PollOutcome = new MisskeyPollOutcome(MisskeyAuthorisationState.Failed);
        var failed = await (await PollAsync()).Content.ReadAsStringAsync();

        start.ShouldNotContain(ProtectedToken);
        foreach (var poll in new[] { created, failed })
        {
            poll.ShouldNotContain(ProtectedToken);
            poll.ShouldNotContain("miauth", Case.Insensitive);
            poll.ShouldNotContain("authorizeUrl", Case.Insensitive);
        }

        failed.ShouldNotContain("owner");
    }

    private static MisskeyPollOutcome AuthorisedOutcome(Guid? renewAccountId, MisskeyIdentity? identity = null) => new(
        MisskeyAuthorisationState.Pending,
        Authorised: new MisskeyAuthorisedAttempt(
            FakeMisskeyAuthorisation.AttemptId, Server, "Misskey Example", ProtectedToken, identity ?? new MisskeyIdentity(UserId, "owner"),
            new MisskeyAuthorisationOptions(null, SourceProcessingMode.Distill, true, null), renewAccountId));

    private async Task<Guid> SeedAccountAsync()
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Mine", Host = Server,
            Port = 443, UseSsl = true, UserName = "owner", ProtectedSecret = "old-protected-secret", Folder = string.Empty, IsEnabled = true,
            ProcessingMode = SourceProcessingMode.Distill, ExternalUserId = UserId,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    private Task<HttpResponseMessage> StartAsync(object body) => _client.PostAsJsonAsync(StartPath, body);

    private Task<HttpResponseMessage> PollAsync() =>
        _client.PostAsync($"{StartPath}/{FakeMisskeyAuthorisation.AttemptId}/poll", content: null);
}
