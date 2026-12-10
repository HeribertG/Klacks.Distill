// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Every route that takes a secret in its body refuses a body over <see cref="SecretRequestLimits.MaxBodyBytes"/> with 413 before
/// it is read (on the real server, which enforces the limit); a normal body still works. A Retry-After from Slack is capped.
/// </summary>
[TestFixture]
public class SecretBodyLimitApiTests
{
    private const string JsonMediaType = "application/json";
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Marker = "oversized-secret-marker";
    private const int AbsurdRetryAfterSeconds = 1_000_000;

    private FakeSlackTokenVerifier _verifier = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier = new FakeSlackTokenVerifier();
        _factory = DistillApiFactory.StartOnKestrel(services => services.AddSingleton<ISlackTokenVerifier>(_verifier));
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
    }

    private static IEnumerable<TestCaseData> SecretRoutes()
    {
        yield return new TestCaseData(HttpMethod.Post, "/api/slack-accounts", "userToken").SetName("{m}(create Slack account)");
        yield return new TestCaseData(HttpMethod.Put, $"/api/slack-accounts/{Guid.NewGuid()}/token", "userToken").SetName("{m}(renew Slack token)");
        yield return new TestCaseData(HttpMethod.Post, "/api/mastodon-accounts", "accessToken").SetName("{m}(create Mastodon account)");
        yield return new TestCaseData(HttpMethod.Put, $"/api/mastodon-accounts/{Guid.NewGuid()}/token", "accessToken")
            .SetName("{m}(renew Mastodon token)");
        yield return new TestCaseData(HttpMethod.Post, "/api/discourse-accounts/authorisations", "forum").SetName("{m}(start Discourse authorisation)");
        yield return new TestCaseData(HttpMethod.Post, "/api/misskey-accounts/authorisations", "server").SetName("{m}(start Misskey authorisation)");
        yield return new TestCaseData(HttpMethod.Post, "/api/source-accounts", "password").SetName("{m}(create mailbox)");
        yield return new TestCaseData(HttpMethod.Put, $"/api/source-accounts/{Guid.NewGuid()}/password", "password").SetName("{m}(change mailbox password)");
        yield return new TestCaseData(HttpMethod.Put, $"/api/source-accounts/{Guid.NewGuid()}/connection", "password")
            .SetName("{m}(change mailbox connection)");
        yield return new TestCaseData(HttpMethod.Put, "/api/llm/providers/deepseek", "apiKey").SetName("{m}(update LLM provider key)");
        yield return new TestCaseData(HttpMethod.Post, "/api/llm/providers", "apiKey").SetName("{m}(create LLM provider)");
        yield return new TestCaseData(HttpMethod.Put, "/api/speech/settings", "apiKey").SetName("{m}(speech settings key)");
        yield return new TestCaseData(HttpMethod.Post, "/api/telegram-sign-ins", "apiHash").SetName("{m}(start Telegram sign-in)");
        yield return new TestCaseData(HttpMethod.Post, $"/api/telegram-sign-ins/accounts/{Guid.NewGuid()}", "phoneNumber")
            .SetName("{m}(renew Telegram sign-in)");
        yield return new TestCaseData(HttpMethod.Post, $"/api/telegram-sign-ins/{Guid.NewGuid()}/code", "code").SetName("{m}(Telegram code)");
        yield return new TestCaseData(HttpMethod.Post, $"/api/telegram-sign-ins/{Guid.NewGuid()}/password", "password")
            .SetName("{m}(Telegram two-step password)");
        yield return new TestCaseData(HttpMethod.Post, "/api/linked-device-links", "phone").SetName("{m}(start a linked-device link)");
        yield return new TestCaseData(HttpMethod.Post, $"/api/linked-device-links/accounts/{Guid.NewGuid()}", "phone")
            .SetName("{m}(re-link a linked-device account)");
    }

    [TestCaseSource(nameof(SecretRoutes))]
    public async Task A_body_over_the_limit_is_refused_with_413_and_never_echoed(HttpMethod method, string path, string secretField)
    {
        var filler = new string('a', SecretRequestLimits.MaxBodyBytes);
        var body = $"{{\"{secretField}\":\"{Marker}{filler}\"}}";
        using var request = new HttpRequestMessage(method, path) { Content = new StringContent(body, Encoding.UTF8, JsonMediaType) };

        var response = await _client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        _verifier.VerifiedTokens.ShouldBeEmpty();
        _factory.Logs.ErrorCount.ShouldBe(0);
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(Marker);
    }

    [Test]
    public async Task The_token_route_still_works_with_a_normal_body()
    {
        var response = await _client.PostAsync(
            "/api/slack-accounts", new StringContent($"{{\"userToken\":\"{Token}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Test]
    public async Task The_token_renewal_route_still_works_with_a_normal_body()
    {
        var created = await _client.PostAsync(
            "/api/slack-accounts", new StringContent($"{{\"userToken\":\"{Token}\"}}", Encoding.UTF8, JsonMediaType));
        var accountId = System.Text.Json.JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();

        var renewed = await _client.PutAsync(
            $"/api/slack-accounts/{accountId}/token", new StringContent($"{{\"userToken\":\"{Token}\"}}", Encoding.UTF8, JsonMediaType));

        renewed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task A_retry_after_from_slack_is_capped()
    {
        _verifier.Result = SlackTokenCheck.Limited(AbsurdRetryAfterSeconds);

        var response = await _client.PostAsync(
            "/api/slack-accounts", new StringContent($"{{\"userToken\":\"{Token}\"}}", Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SecretRequestLimits.MaxRetryAfterSeconds));
    }
}
