// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// Runs the real Slack client against the fake Slack through every Slack route, refusals included, and scans every response and every
/// log line of the application for the tokens and for a message text Slack sent. Also checks that every request went to the fixed host
/// with the token in the header only, and that a malformed token is refused before any request is made. The host logs at the levels of
/// its own configuration (Information): the request lines of the HTTP client (method and address) are scanned. One test raises the
/// Slack HTTP client categories to Trace, proves that their header lines (with the Authorization header) were produced, and scans them.
/// </summary>
[TestFixture]
public class SlackTokenLeakApiTests
{
    private const string FirstToken = "xoxp-1111-2222-first-token-marker-4c5d";
    private const string SecondToken = "xoxp-3333-4444-second-token-marker-6e7f";
    private const string RefusedToken = "xoxp-5555-6666-refused-token-marker-8a9b";
    private const string MalformedMarker = "malformed-token-marker-0c1d";
    private const string MessageText = "Quarterly numbers for the board, message-text-marker-2e3f";
    private const string SlackAccountsPath = "/api/slack-accounts";
    private const string HttpClientLogCategoryPrefix = "System.Net.Http.HttpClient." + SlackApiConstants.HttpClientName;
    private const string JsonMediaType = "application/json";
    private const int TooLongTokenLength = 801;
    private const string AuthorizationHeaderName = "Authorization";
    private const string LogicalHandlerSuffix = ".LogicalHandler";
    private const string ClientHandlerSuffix = ".ClientHandler";

    private FakeSlackHttpHandler _slack = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _slack = new FakeSlackHttpHandler();
        _slack.On(SlackApiMethods.AuthTest, request => request.AuthorizationParameter == RefusedToken
            ? FakeSlackAnswer.Error("invalid_auth")
            : FakeSlackAnswer.Json(SlackJson.AuthTest("T0TEAM01", "Example Team", "U0SELF01", "anna", "https://example.slack.com/")));
        _slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null));
        _slack.OnJson(
            SlackApiMethods.SearchMessages,
            SlackJson.Search(1, 1, SlackJson.Match("C0CHAN01", "general", "1764230400.000100", "U0ANNA01", MessageText)));
        _slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User("Anna", "Anna Muster", "anna"));
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task No_token_appears_in_a_response_or_a_log_line_and_every_call_goes_to_the_fixed_host()
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var responses = new List<string>();

        var created = await client.PostAsJsonAsync(SlackAccountsPath, new { userToken = FirstToken });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var createdText = await created.Content.ReadAsStringAsync();
        responses.Add(createdText);
        var accountId = JsonDocument.Parse(createdText).RootElement.GetProperty("accountId").GetGuid();

        responses.Add(await Collect(await client.PutAsJsonAsync($"{SlackAccountsPath}/{accountId}/token", new { userToken = SecondToken }), HttpStatusCode.NoContent));
        responses.Add(await Collect(await client.PostAsync($"/api/source-accounts/{accountId}/test", null), HttpStatusCode.OK));
        responses.Add(await Collect(await client.PutAsJsonAsync($"{SlackAccountsPath}/{accountId}/token", new { userToken = RefusedToken }), HttpStatusCode.FailedDependency));
        responses.Add(await Collect(await client.PostAsJsonAsync(SlackAccountsPath, new { userToken = RefusedToken }), HttpStatusCode.FailedDependency));
        responses.Add(await Collect(
            await client.PostAsync(SlackAccountsPath, new StringContent("{\"userToken\":\"" + FirstToken + " x\"}", Encoding.UTF8, JsonMediaType)),
            HttpStatusCode.BadRequest));
        responses.Add(await client.GetStringAsync("/api/source-accounts"));

        var secrets = new[]
        {
            ("first Slack user token", FirstToken), ("second Slack user token", SecondToken), ("refused Slack user token", RefusedToken),
            ("Slack message text", MessageText),
        };
        SecretLeakScan.FindLeak(secrets, [], responses, factory.Logs.Entries).ShouldBeNull();
        _slack.RequestsFor(SlackApiMethods.SearchMessages).ShouldNotBeEmpty();
        _slack.Requests.ShouldAllBe(request => request.Uri.Host == "slack.com" && request.Uri.Scheme == "https");
        _slack.Requests.ShouldAllBe(request => !request.Uri.AbsoluteUri.Contains("xoxp-") && !request.Body.Contains("xoxp-"));
        factory.Logs.Entries.ShouldContain(entry => entry.Category.StartsWith(HttpClientLogCategoryPrefix, StringComparison.Ordinal));
    }

    [Test]
    public async Task With_the_slack_http_client_logging_at_trace_no_token_appears_in_a_header_line()
    {
        using var factory = CreateFactory(services => services.AddLogging(logging => logging.AddFilter(HttpClientLogCategoryPrefix, LogLevel.Trace)));
        using var client = await factory.CreateSignedInClientAsync();

        var created = await client.PostAsJsonAsync(SlackAccountsPath, new { userToken = FirstToken });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        await Collect(await client.PutAsJsonAsync($"{SlackAccountsPath}/{accountId}/token", new { userToken = SecondToken }), HttpStatusCode.NoContent);
        await Collect(await client.PostAsync($"/api/source-accounts/{accountId}/test", null), HttpStatusCode.OK);

        var headerLines = factory.Logs.Entries
            .Where(entry => entry.Category.StartsWith(HttpClientLogCategoryPrefix, StringComparison.Ordinal)
                && entry.Message.Contains(AuthorizationHeaderName, StringComparison.Ordinal))
            .ToList();
        headerLines.Select(entry => entry.Category).ShouldContain(HttpClientLogCategoryPrefix + LogicalHandlerSuffix);
        headerLines.Select(entry => entry.Category).ShouldContain(HttpClientLogCategoryPrefix + ClientHandlerSuffix);
        var secrets = new[] { ("first Slack user token", FirstToken), ("second Slack user token", SecondToken), ("Slack message text", MessageText) };
        SecretLeakScan.FindLeak(secrets, [], [], factory.Logs.Entries).ShouldBeNull();
        string.Join("\n", headerLines.Select(entry => entry.Message)).ShouldNotContain("xoxp-");
    }

    private static IEnumerable<TestCaseData> MalformedTokens()
    {
        yield return new TestCaseData("xoxp-1111\n" + MalformedMarker).SetName("{m}(line feed inside)");
        yield return new TestCaseData("xoxp-1111-" + MalformedMarker + "\n").SetName("{m}(trailing line feed)");
        yield return new TestCaseData("xoxp-1111\r\nX-Injected: " + MalformedMarker).SetName("{m}(header injection)");
        yield return new TestCaseData("xoxp-1111\u0001" + MalformedMarker).SetName("{m}(control character)");
        yield return new TestCaseData("xoxp-1111 " + MalformedMarker).SetName("{m}(space inside)");
        yield return new TestCaseData("xoxb-1111-" + MalformedMarker).SetName("{m}(bot token)");
        yield return new TestCaseData(string.Empty).SetName("{m}(empty)");
        yield return new TestCaseData("xoxp-" + MalformedMarker + new string('a', TooLongTokenLength)).SetName("{m}(too long)");
    }

    [TestCaseSource(nameof(MalformedTokens))]
    public async Task A_malformed_token_is_a_bad_request_before_any_slack_call_and_is_never_echoed(string token)
    {
        using var factory = CreateFactory();
        using var client = await factory.CreateSignedInClientAsync();
        var created = await client.PostAsJsonAsync(SlackAccountsPath, new { userToken = FirstToken });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var requestsBefore = _slack.Requests.Count;
        var body = JsonSerializer.Serialize(new { userToken = token });

        var create = await client.PostAsync(SlackAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));
        var renew = await client.PutAsync($"{SlackAccountsPath}/{accountId}/token", new StringContent(body, Encoding.UTF8, JsonMediaType));

        create.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        renew.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _slack.Requests.Count.ShouldBe(requestsBefore);
        var responses = new[] { await Collect(create, HttpStatusCode.BadRequest), await Collect(renew, HttpStatusCode.BadRequest) };
        if (token.Length > 0)
        {
            SecretLeakScan.FindLeak([("malformed Slack user token", MalformedMarker)], [], responses, factory.Logs.Entries).ShouldBeNull();
        }

        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.CountAsync()).ShouldBe(1);
    }

    private DistillApiFactory CreateFactory(Action<IServiceCollection>? extra = null) => new(services =>
    {
        services.AddHttpClient(SlackApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _slack);
        services.AddSingleton<ISlackRequestPacer>(new ImmediateSlackRequestPacer());
        extra?.Invoke(services);
    });

    private static async Task<string> Collect(HttpResponseMessage response, HttpStatusCode expected)
    {
        response.StatusCode.ShouldBe(expected);
        return string.Join("\n", response.Headers.Select(header => $"{header.Key}: {string.Join(",", header.Value)}"))
            + "\n" + await response.Content.ReadAsStringAsync();
    }
}
