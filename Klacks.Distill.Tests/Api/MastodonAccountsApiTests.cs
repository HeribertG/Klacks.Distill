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
public class MastodonAccountsApiTests
{
    private const string MastodonAccountsPath = "/api/mastodon-accounts";
    private const string SourceAccountsPath = "/api/source-accounts";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string NewToken = "mastodon-new-token-marker-1a2b3c4d5e6f";
    private const string Instance = "social.example";
    private const string OtherAccountId = "2002";
    private const string JsonMediaType = "application/json";
    private const int TooLongTokenLength = 201;
    private const int TooLongNameLength = 201;
    private const int TooLongInstanceLength = 301;
    private const int ParallelCreates = 8;
    private const int RetryAfterSeconds = 120;
    private const int AbsurdRetryAfterSeconds = 1_000_000;

    private FakeMastodonTokenVerifier _verifier = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [OneTimeSetUp]
    public async Task OneTimeSetUp()
    {
        await TestDatabase.ResetAsync();
        _verifier = new FakeMastodonTokenVerifier();
        _factory = new DistillApiFactory(services => services.AddSingleton<IMastodonTokenVerifier>(_verifier));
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
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity);
        _verifier.ResultFor = null;
    }

    [Test]
    public async Task A_valid_token_creates_a_mastodon_account_that_the_list_shows_without_the_token()
    {
        var response = await CreateAsync(new { instance = "https://Social.Example/", accessToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain(Token);
        var body = JsonDocument.Parse(text).RootElement;
        var accountId = body.GetProperty("accountId").GetGuid();
        body.GetProperty("instanceHost").GetString().ShouldBe(Instance);
        body.GetProperty("acct").GetString().ShouldBe("owner@social.example");
        body.GetProperty("scopesProven").GetBoolean().ShouldBeFalse();

        var listText = await _client.GetStringAsync(SourceAccountsPath);
        listText.ShouldNotContain(Token);
        var listed = JsonDocument.Parse(listText).RootElement.EnumerateArray().Single();
        listed.GetProperty("id").GetGuid().ShouldBe(accountId);
        listed.GetProperty("kind").GetString().ShouldBe("Mastodon");
        listed.GetProperty("authKind").GetString().ShouldBe("MastodonToken");
        listed.GetProperty("processingMode").GetString().ShouldBe("Distill");
        listed.GetProperty("aiAllowed").GetBoolean().ShouldBeTrue();
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeTrue();
        listed.GetProperty("includeBotMessages").GetBoolean().ShouldBeTrue();
        listed.GetProperty("host").GetString().ShouldBe(Instance);
        listed.GetProperty("userName").GetString().ShouldBe("owner@social.example");
        listed.GetProperty("displayName").GetString().ShouldBe("owner@social.example");
        listed.GetProperty("folder").GetString().ShouldBeEmpty();
        listed.GetProperty("needsSignIn").GetBoolean().ShouldBeFalse();
    }

    private static IEnumerable<TestCaseData> MalformedBodies()
    {
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"   \"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"short\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"has an inner space 1234567890\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"line\\nbreak-inside-1234567890\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"trailing-break-1234567890\\n\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"tab\\tinside-1234567890\"}");
        yield return new TestCaseData("{\"instance\":\"" + Instance + "\",\"accessToken\":\"" + new string('a', TooLongTokenLength) + "\"}");
        yield return new TestCaseData("{\"accessToken\":\"" + Token + "\"}");
        yield return new TestCaseData("{\"instance\":\"\",\"accessToken\":\"" + Token + "\"}");
        yield return new TestCaseData("{\"instance\":\"" + new string('a', TooLongInstanceLength) + "\",\"accessToken\":\"" + Token + "\"}");
        yield return new TestCaseData(
            "{\"instance\":\"" + Instance + "\",\"displayName\":\"" + new string('n', TooLongNameLength) + "\",\"accessToken\":\"" + Token + "\"}");
        yield return new TestCaseData("{}");
    }

    [TestCaseSource(nameof(MalformedBodies))]
    public async Task A_malformed_body_is_a_bad_request_and_nothing_is_sent_to_the_instance(string body)
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(MastodonAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [TestCase("http://social.example")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("social.example:8443")]
    [TestCase("social.example/path")]
    public async Task An_instance_the_host_rule_refuses_is_a_bad_request_and_the_instance_is_not_asked(string instance)
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await CreateAsync(new { instance, accessToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_given_name_that_is_empty_after_cleaning_is_a_bad_request_and_the_instance_is_not_asked()
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await CreateAsync(new { instance = Instance, accessToken = Token, displayName = char.ConvertFromUtf32(0x202E) });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
    }

    [Test]
    public async Task Missing_and_writable_scopes_are_a_precondition_failure_that_names_them_and_nothing_else()
    {
        _verifier.Result = MastodonTokenCheck.Missing(["profile", "read:notifications"]);
        var missing = await CreateAsync(new { instance = Instance, accessToken = Token });
        _verifier.Result = MastodonTokenCheck.Writable(["other", "write:statuses"]);
        var writable = await CreateAsync(new { instance = Instance, accessToken = Token });

        missing.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        writable.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var missingBody = JsonDocument.Parse(await missing.Content.ReadAsStringAsync()).RootElement;
        var writableBody = JsonDocument.Parse(await writable.Content.ReadAsStringAsync()).RootElement;
        missingBody.EnumerateObject().Select(property => property.Name).ShouldBe(["missingScopes", "writableScopes"], ignoreOrder: true);
        missingBody.GetProperty("missingScopes").EnumerateArray().Select(scope => scope.GetString()).ShouldBe(["profile", "read:notifications"]);
        missingBody.GetProperty("writableScopes").GetArrayLength().ShouldBe(0);
        writableBody.GetProperty("writableScopes").EnumerateArray().Select(scope => scope.GetString()).ShouldBe(["other", "write:statuses"]);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_account_created_as_notify_only_is_stored_and_listed_in_that_mode_from_the_start()
    {
        var response = await CreateAsync(
            new { instance = Instance, accessToken = Token, processingMode = "NotifyOnly", notifyPreviewEnabled = false, includeBotMessages = false });

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var listed = JsonDocument.Parse(await _client.GetStringAsync(SourceAccountsPath)).RootElement.EnumerateArray().Single();
        listed.GetProperty("processingMode").GetString().ShouldBe("NotifyOnly");
        listed.GetProperty("notifyPreviewEnabled").GetBoolean().ShouldBeFalse();
        listed.GetProperty("includeBotMessages").GetBoolean().ShouldBeFalse();
        await using var context = TestDatabase.CreateContext();
        var stored = await context.SourceAccounts.SingleAsync();
        stored.ProcessingMode.ShouldBe(SourceProcessingMode.NotifyOnly);
        stored.Host.ShouldBe(Instance);
        stored.Port.ShouldBe(443);
        stored.UseSsl.ShouldBeTrue();
        stored.ExternalUserId.ShouldBe("1001");
    }

    [TestCase("\"Bogus-mode-marker\"")]
    [TestCase("7")]
    [TestCase("-1")]
    public async Task An_unknown_processing_mode_is_refused_without_echo_and_without_asking_the_instance(string mode)
    {
        var body = $"{{\"instance\":\"{Instance}\",\"accessToken\":\"{Token}\",\"processingMode\":{mode}}}";
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(MastodonAccountsPath, new StringContent(body, Encoding.UTF8, JsonMediaType));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var text = await response.Content.ReadAsStringAsync();
        text.ShouldNotContain("Bogus");
        text.ShouldNotContain(Token);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_refused_token_a_rate_limit_and_an_unusable_instance_have_their_status_codes()
    {
        _verifier.Result = MastodonTokenCheck.Refused();
        (await CreateAsync(new { instance = Instance, accessToken = Token })).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);

        _verifier.Result = MastodonTokenCheck.Limited(RetryAfterSeconds);
        var limited = await CreateAsync(new { instance = Instance, accessToken = Token });
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(RetryAfterSeconds));

        _verifier.Result = MastodonTokenCheck.Unavailable();
        (await CreateAsync(new { instance = Instance, accessToken = Token })).StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_retry_after_of_an_absurd_size_is_capped()
    {
        _verifier.Result = MastodonTokenCheck.Limited(AbsurdRetryAfterSeconds);

        var response = await CreateAsync(new { instance = Instance, accessToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter!.Delta.ShouldBe(TimeSpan.FromSeconds(SecretRequestLimits.MaxRetryAfterSeconds));
    }

    [Test]
    public async Task Parallel_creates_for_the_same_instance_and_account_store_exactly_one_account()
    {
        var responses = await Task.WhenAll(
            Enumerable.Range(0, ParallelCreates).Select(_ => CreateAsync(new { instance = Instance, accessToken = Token })));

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

        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = OtherAccountId });
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);

        _verifier.Result = MastodonTokenCheck.Refused();
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.FailedDependency);

        _verifier.Result = MastodonTokenCheck.Missing(["profile"]);
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);

        _verifier.Result = MastodonTokenCheck.Limited(RetryAfterSeconds);
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);

        _verifier.Result = MastodonTokenCheck.Unavailable();
        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.BadGateway);

        var badRequest = await _client.PutAsync(
            $"{MastodonAccountsPath}/{accountId}/token", new StringContent("{\"accessToken\":\"short\"}", Encoding.UTF8, JsonMediaType));
        badRequest.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await CountAccountsAsync()).ShouldBe(1);
    }

    [Test]
    public async Task A_renewal_uses_the_stored_host_and_changes_only_the_secret()
    {
        var accountId = await CreateAccountAsync();
        var secretBefore = await ReadSecretAsync(accountId);
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity);

        (await RenewAsync(accountId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        _verifier.Hosts.ShouldAllBe(host => host == Instance);
        (await ReadSecretAsync(accountId)).ShouldNotBe(secretBefore);
    }

    [Test]
    public async Task A_renewal_with_a_token_of_another_account_changes_nothing_and_names_no_id()
    {
        var accountId = await CreateAccountAsync();
        var storedBefore = await ReadSecretAsync(accountId);
        _verifier.Result = MastodonTokenCheck.Valid(FakeMastodonTokenVerifier.DefaultIdentity with { AccountId = OtherAccountId });
        _factory.Logs.Clear();

        var response = await RenewAsync(accountId, NewToken);

        response.StatusCode.ShouldBe(HttpStatusCode.UnprocessableEntity);
        (await response.Content.ReadAsStringAsync()).ShouldNotContain(OtherAccountId);
        string.Join("\n", _factory.Logs.AllText).ShouldNotContain(OtherAccountId);
        (await ReadSecretAsync(accountId)).ShouldBe(storedBefore);
    }

    [Test]
    public async Task A_mail_account_cannot_get_a_mastodon_token()
    {
        var mail = await _client.PostAsJsonAsync(
            SourceAccountsPath, new { displayName = "Mail", host = "imap.example.test", port = 993, useSsl = true, userName = "u", password = "p" });
        var mailId = Guid.Parse((await mail.Content.ReadAsStringAsync()).Trim('"'));

        (await RenewAsync(mailId, NewToken)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        _verifier.VerifiedTokens.ShouldNotContain(NewToken);
    }

    [Test]
    public async Task A_wrong_content_type_is_415()
    {
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await _client.PostAsync(MastodonAccountsPath, new StringContent("instance=x", Encoding.UTF8, "text/plain"));

        response.StatusCode.ShouldBe(HttpStatusCode.UnsupportedMediaType);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
    }

    [Test]
    public async Task Without_a_session_every_route_is_401()
    {
        using var anonymous = _factory.CreateGuardedClient(allowAutoRedirect: false);
        var checksBefore = _verifier.VerifiedTokens.Count;

        (await anonymous.PostAsJsonAsync(MastodonAccountsPath, new { instance = Instance, accessToken = Token })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        (await anonymous.PutAsJsonAsync($"{MastodonAccountsPath}/{Guid.NewGuid()}/token", new { accessToken = NewToken })).StatusCode
            .ShouldBe(HttpStatusCode.Unauthorized);
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
    }

    [Test]
    public async Task The_request_guard_applies()
    {
        using var unguarded = await _factory.CreateSignedInClientAsync(guarded: false);
        var checksBefore = _verifier.VerifiedTokens.Count;

        var response = await unguarded.PostAsJsonAsync(MastodonAccountsPath, new { instance = Instance, accessToken = Token });

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        unguarded.DefaultRequestHeaders.Contains(RequestGuardHeaders.RequiredHeaderName).ShouldBeFalse();
        _verifier.VerifiedTokens.Count.ShouldBe(checksBefore);
        (await CountAccountsAsync()).ShouldBe(0);
    }

    [Test]
    public async Task The_connection_test_of_a_mastodon_account_checks_the_token_and_flags_a_refused_one()
    {
        var accountId = await CreateAccountAsync();

        var connected = JsonDocument.Parse(await (await _client.PostAsync($"{SourceAccountsPath}/{accountId}/test", null)).Content.ReadAsStringAsync()).RootElement;
        connected.GetProperty("ok").GetBoolean().ShouldBeTrue();
        connected.GetProperty("kind").GetString().ShouldBe("Connected");
        connected.GetProperty("messageCount").ValueKind.ShouldBe(JsonValueKind.Null);

        _verifier.Result = MastodonTokenCheck.Refused();
        var refused = JsonDocument.Parse(await (await _client.PostAsync($"{SourceAccountsPath}/{accountId}/test", null)).Content.ReadAsStringAsync()).RootElement;
        refused.GetProperty("kind").GetString().ShouldBe("SignInRequired");
        await using var context = TestDatabase.CreateContext();
        (await context.SourceAccounts.SingleAsync()).NeedsSignIn.ShouldBeTrue();
    }

    [Test]
    public async Task The_response_never_contains_the_token()
    {
        var created = await CreateAsync(new { instance = Instance, accessToken = Token });
        var accountId = JsonDocument.Parse(await created.Content.ReadAsStringAsync()).RootElement.GetProperty("accountId").GetGuid();
        var texts = new List<string> { await created.Content.ReadAsStringAsync() };
        var renewed = await RenewAsync(accountId, NewToken);
        texts.Add(await renewed.Content.ReadAsStringAsync());
        _verifier.Result = MastodonTokenCheck.Refused();
        texts.Add(await (await RenewAsync(accountId, NewToken)).Content.ReadAsStringAsync());
        texts.Add(await _client.GetStringAsync(SourceAccountsPath));

        texts.ShouldAllBe(text => !text.Contains(Token, StringComparison.Ordinal) && !text.Contains(NewToken, StringComparison.Ordinal));
    }

    private Task<HttpResponseMessage> CreateAsync(object body) => _client.PostAsJsonAsync(MastodonAccountsPath, body);

    private Task<HttpResponseMessage> RenewAsync(Guid accountId, string token) =>
        _client.PutAsJsonAsync($"{MastodonAccountsPath}/{accountId}/token", new { accessToken = token });

    private async Task<Guid> CreateAccountAsync()
    {
        var response = await CreateAsync(new { instance = Instance, accessToken = Token });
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
