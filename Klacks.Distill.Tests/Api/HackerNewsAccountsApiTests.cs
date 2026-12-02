// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Presentation.Constants;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The Hacker News create route: one status per outcome, the session and request guard, the body limit, and an answer that holds
/// only the account id and the user name.
/// </summary>
[TestFixture]
public class HackerNewsAccountsApiTests
{
    private const string HackerNewsAccountsPath = "/api/hacker-news-accounts";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string UserName = "Owner_Name-1";
    private const string JsonMediaType = "application/json";
    private const string Marker = "oversized-body-marker";
    private const int TooLongNameLength = 201;

    private FakeHackerNewsUserLookup _lookup = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _lookup = new FakeHackerNewsUserLookup();
        _factory = DistillApiFactory.StartOnKestrel(services => services.AddSingleton<IHackerNewsUserLookup>(_lookup));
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
        _lookup.Result = HackerNewsUserCheckKind.Found;
        _lookup.CheckedNames.Clear();
    }

    [Test]
    public async Task A_found_user_is_201_and_the_list_shows_the_account()
    {
        var response = await CreateAsync(new { userName = $" {UserName} " });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var accountId = body.GetProperty("accountId").GetGuid();
        body.GetProperty("userName").GetString().ShouldBe(UserName);
        _lookup.CheckedNames.ShouldBe([UserName]);

        var listed = JsonDocument.Parse(await _client.GetStringAsync(SourceAccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(accountId);
        listed.GetProperty("kind").GetString().ShouldBe("HackerNews");
        listed.GetProperty("authKind").GetString().ShouldBe("PublicProfile");
        listed.GetProperty("processingMode").GetString().ShouldBe("Distill");
        listed.GetProperty("aiAllowed").GetBoolean().ShouldBeTrue();
        listed.GetProperty("host").GetString().ShouldBeEmpty();
        listed.GetProperty("userName").GetString().ShouldBe(UserName);
        listed.GetProperty("displayName").GetString().ShouldBe(UserName);
        listed.GetProperty("folder").GetString().ShouldBeEmpty();
        listed.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task The_answer_never_holds_more_than_id_and_user_name()
    {
        var response = await CreateAsync(new { userName = UserName, displayName = "Given" });

        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.EnumerateObject().Select(property => property.Name)
            .ShouldBe(["accountId", "userName"], ignoreOrder: true);
    }

    private static IEnumerable<TestCaseData> BadBodies()
    {
        yield return new TestCaseData("{}").SetName("{m}(no user name)");
        yield return new TestCaseData("{\"userName\":\"\"}").SetName("{m}(empty)");
        yield return new TestCaseData("{\"userName\":\"p g\"}").SetName("{m}(inner space)");
        yield return new TestCaseData("{\"userName\":\"pg/../x\"}").SetName("{m}(path)");
        yield return new TestCaseData("{\"userName\":\"" + new string('a', HackerNewsUserName.MaxLength + 1) + "\"}").SetName("{m}(too long)");
        yield return new TestCaseData("{\"userName\":\"pg\",\"displayName\":\"\\u200B\"}").SetName("{m}(empty name)");
        yield return new TestCaseData("{\"userName\":\"pg\",\"displayName\":\"" + new string('n', TooLongNameLength) + "\"}")
            .SetName("{m}(name too long)");
        yield return new TestCaseData("{\"userName\":\"pg\",\"processingMode\":\"Other\"}").SetName("{m}(unknown mode)");
    }

    [TestCaseSource(nameof(BadBodies))]
    public async Task A_bad_body_is_400_and_nothing_is_asked(string body)
    {
        var response = await _client.PostAsync(HackerNewsAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _lookup.CheckedNames.ShouldBeEmpty();
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_unknown_user_is_424()
    {
        _lookup.Result = HackerNewsUserCheckKind.NotFound;

        (await CreateAsync(new { userName = UserName })).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_unavailable_api_is_502()
    {
        _lookup.Result = HackerNewsUserCheckKind.Unavailable;

        (await CreateAsync(new { userName = UserName })).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_same_user_twice_is_422()
    {
        (await CreateAsync(new { userName = UserName })).StatusCode.ShouldBe(HttpStatusCode.Created);

        (await CreateAsync(new { userName = UserName })).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await CountAccountsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_notify_only_account_is_stored_in_that_mode()
    {
        (await CreateAsync(new { userName = UserName, processingMode = "NotifyOnly", notifyPreviewEnabled = false }))
            .StatusCode.ShouldBe(HttpStatusCode.Created);

        var listed = JsonDocument.Parse(await _client.GetStringAsync(SourceAccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("processingMode").GetString().ShouldBe("NotifyOnly");
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task Without_a_session_it_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient();

        (await anonymous.PostAsJsonAsync(HackerNewsAccountsPath, new { userName = UserName })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        _lookup.CheckedNames.ShouldBeEmpty();
    }

    [Test]
    public async Task Without_the_request_guard_header_it_is_403()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);

        var response = await unguarded.PostAsJsonAsync(HackerNewsAccountsPath, new { userName = UserName });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unguarded.DefaultRequestHeaders.Contains(RequestGuardHeaders.RequiredHeaderName).ShouldBeFalse();
        _lookup.CheckedNames.ShouldBeEmpty();
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_body_over_16_kb_is_413()
    {
        var body = $"{{\"userName\":\"{Marker}{new string('a', SecretRequestLimits.MaxBodyBytes)}\"}}";

        var response = await _client.PostAsync(HackerNewsAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(Marker);
        _lookup.CheckedNames.ShouldBeEmpty();
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(Marker);
    }

    private Task<HttpResponseMessage> CreateAsync(object body) => _client.PostAsJsonAsync(HackerNewsAccountsPath, body);

    private static async Task<int> CountAccountsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.CountAsync();
    }
}
