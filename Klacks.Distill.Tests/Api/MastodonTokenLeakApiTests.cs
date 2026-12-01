// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Runs the real Mastodon client and token check against the fake instance through every Mastodon route, refusals included, and scans
/// every response and every log line of the application for the tokens, the message text the instance sent, the instance host and the
/// account id. Also checks that every request went to the stored host over https with the token in the header only, and that a
/// malformed token is refused before any request is made.
/// </summary>
[TestFixture]
public class MastodonTokenLeakApiTests
{
    private const string FirstToken = "mastodon-first-token-marker-4c5d6e7f";
    private const string SecondToken = "mastodon-second-token-marker-6e7f8a9b";
    private const string RefusedToken = "mastodon-refused-token-marker-8a9b0c1d";
    private const string OtherToken = "mastodon-other-token-marker-0c1d2e3f";
    private const string MalformedMarker = "malformed-token-marker-0c1d";
    private const string MessageText = "Quarterly numbers for the board, message-text-marker-2e3f";
    private const string Host = "leakcheck.example";
    private const string AccountId = "7770001234567";
    private const string OtherAccountId = "7770009999999";
    private const string MastodonAccountsPath = "/api/mastodon-accounts";
    private const string AppPath = "api/v1/apps/verify_credentials";
    private const string MePath = "api/v1/accounts/verify_credentials";
    private const string ListPath = "api/v1/notifications";
    private const string JsonMediaType = "application/json";
    private const int TooLongTokenLength = 201;

    private FakeMastodonHttpHandler _instance = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _instance = new FakeMastodonHttpHandler();
        _instance.On(AppPath, request => request.AuthorizationParameter == RefusedToken
            ? FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized)
            : FakeMastodonAnswer.Json(MastodonTestJson.App("read:notifications", "profile")));
        _instance.On(MePath, request => FakeMastodonAnswer.Json(
            MastodonTestJson.Account(request.AuthorizationParameter == OtherToken ? OtherAccountId : AccountId, "owner", "Owner")));
        _instance.OnJson(ListPath, MastodonTestJson.List(MastodonTestJson.Notification("5550007654321", content: $"<p>{MessageText}</p>")));
    }

    [TearDown]
    public void TearDown() => _instance.Dispose();

    [Test]
    public async Task No_token_host_id_or_text_appears_in_a_response_or_a_log_line_and_every_call_goes_to_the_stored_host()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var created = await client.PostAsJsonAsync(MastodonAccountsPath, new { instance = Host, accessToken = FirstToken });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var createdText = await created.Content.ReadAsStringAsync();
        responses.Add(createdText);
        var accountId = JsonDocument.Parse(createdText).RootElement.GetProperty("accountId").GetGuid();

        responses.Add(await Collect(await client.PutAsJsonAsync($"{MastodonAccountsPath}/{accountId}/token", new { accessToken = SecondToken }), HttpStatusCode.NoContent));
        responses.Add(await Collect(await client.PostAsync($"/api/source-accounts/{accountId}/test", null), HttpStatusCode.OK));
        responses.Add(await Collect(await client.PutAsJsonAsync($"{MastodonAccountsPath}/{accountId}/token", new { accessToken = RefusedToken }), HttpStatusCode.FailedDependency));
        responses.Add(await Collect(await client.PutAsJsonAsync($"{MastodonAccountsPath}/{accountId}/token", new { accessToken = OtherToken }), HttpStatusCode.UnprocessableEntity));
        responses.Add(await Collect(await client.PostAsJsonAsync(MastodonAccountsPath, new { instance = Host, accessToken = RefusedToken }), HttpStatusCode.FailedDependency));
        responses.Add(await Collect(
            await client.PostAsync(MastodonAccountsPath, new StringContent("{\"instance\":\"" + Host + "\",\"accessToken\":\"" + FirstToken + " x\"}", Encoding.UTF8, JsonMediaType)),
            HttpStatusCode.BadRequest));
        responses.Add(await client.GetStringAsync("/api/source-accounts"));

        var secrets = new[]
        {
            ("first Mastodon token", FirstToken), ("second Mastodon token", SecondToken), ("refused Mastodon token", RefusedToken),
            ("other Mastodon token", OtherToken), ("Mastodon message text", MessageText),
        };
        var logOnly = new[] { ("Mastodon account id", AccountId), ("other Mastodon account id", OtherAccountId), ("instance host", Host) };
        SecretLeakScan.FindLeak(secrets, logOnly, responses, factory.Logs.Entries).ShouldBeNull();
        _instance.RequestsFor(ListPath).ShouldNotBeEmpty();
        _instance.Requests.ShouldAllBe(request => request.Uri.Host == Host && request.Uri.Scheme == Uri.UriSchemeHttps && request.HttpMethod == HttpMethod.Get);
        _instance.Requests.ShouldAllBe(request => !request.Uri.AbsoluteUri.Contains("marker") && !request.Body.Contains("marker"));
        _instance.Requests.ShouldAllBe(request => request.AuthorizationScheme == "Bearer");
        factory.Logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith("System.Net.Http.HttpClient.Mastodon", StringComparison.Ordinal));
    }

    private static IEnumerable<TestCaseData> MalformedTokens()
    {
        yield return new TestCaseData("token-1111\n" + MalformedMarker).SetName("{m}(line feed inside)");
        yield return new TestCaseData("token-1111-" + MalformedMarker + "\n").SetName("{m}(trailing line feed)");
        yield return new TestCaseData("token-1111\r\nX-Injected: " + MalformedMarker).SetName("{m}(header injection)");
        yield return new TestCaseData("token-1111\u0001" + MalformedMarker).SetName("{m}(control character)");
        yield return new TestCaseData("token-1111 " + MalformedMarker).SetName("{m}(space inside)");
        yield return new TestCaseData("short-" + MalformedMarker[..4]).SetName("{m}(too short)");
        yield return new TestCaseData(string.Empty).SetName("{m}(empty)");
        yield return new TestCaseData(MalformedMarker + new string('a', TooLongTokenLength)).SetName("{m}(too long)");
    }

    [TestCaseSource(nameof(MalformedTokens))]
    public async Task A_malformed_token_is_a_bad_request_before_any_instance_call_and_is_never_echoed(string token)
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync(MastodonAccountsPath, new { instance = Host, accessToken = FirstToken });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var requestsBefore = _instance.Requests.Count;
        var body = JsonSerializer.Serialize(new { instance = Host, accessToken = token });

        var create = await client.PostAsync(MastodonAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));
        var renew = await client.PutAsync($"{MastodonAccountsPath}/{accountId}/token", new StringContent(body, Encoding.UTF8, JsonMediaType));

        create.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        renew.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _instance.Requests.Count.ShouldBe(requestsBefore);
        var responses = new[] { await Collect(create, HttpStatusCode.BadRequest), await Collect(renew, HttpStatusCode.BadRequest) };
        if (token.Length > 0)
        {
            SecretLeakScan.FindLeak([("malformed Mastodon token", MalformedMarker)], [], responses, factory.Logs.Entries).ShouldBeNull();
        }

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    private DistillApiFactory CreateFactory() => new(services =>
        services.AddHttpClient(MastodonApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _instance));

    private static async Task<string> Collect(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return string.Join("\n", response.Headers.Select(header => $"{header.Key}: {string.Join(",", header.Value)}"))
            + "\n" + await response.Content.ReadAsStringAsync();
    }
}
