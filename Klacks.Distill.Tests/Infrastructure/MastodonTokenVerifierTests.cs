// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Runs the real token check and the real client against the fake instance on a test host; nothing leaves the process.
/// </summary>
[TestFixture]
public class MastodonTokenVerifierTests
{
    private const string Host = "social.example";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string HostileScope = "write<script>alert('scope-marker-9d0e')</script>";
    private const string AppPath = "api/v1/apps/verify_credentials";
    private const string MePath = "api/v1/accounts/verify_credentials";
    private const string ListPath = "api/v1/notifications";
    private const int RetryAfterSeconds = 17;

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeMastodonHttpHandler _instance = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _instance = new FakeMastodonHttpHandler();
        _logs = new LogCapture();
        _instance.OnJson(AppPath, MastodonTestJson.App("read:notifications", "profile"));
        _instance.OnJson(MePath, MastodonTestJson.Account());
        _instance.OnJson(ListPath, "[]");
    }

    [TearDown]
    public void TearDown() => _instance.Dispose();

    [Test]
    public async Task A_malformed_token_is_refused_without_a_call()
    {
        var check = await CreateVerifier().VerifyAsync(AccountId, Host, "short", CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Refused);
        _instance.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_valid_read_only_token_gives_the_identity()
    {
        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        check.Identity!.AccountId.ShouldBe("1001");
        check.Identity.Acct.ShouldBe("owner");
        check.Identity.DisplayName.ShouldBe("Owner");
        check.MissingScopes.ShouldBeEmpty();
        check.WritableScopes.ShouldBeEmpty();
        check.ScopesProven.ShouldBeTrue();
    }

    [TestCase("{\"scopes\":\"read:notifications profile\"}")]
    [TestCase("{\"scopes\":[\"read\"]}")]
    [TestCase("{\"scopes\":[\"read:notifications\",\"profile\",\"read:accounts\"]}")]
    public async Task Registered_read_only_scopes_in_either_form_are_proven(string json)
    {
        _instance.OnJson(AppPath, json);

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        check.ScopesProven.ShouldBeTrue();
    }

    [TestCase("{\"name\":\"distill\"}")]
    [TestCase("{\"scopes\":null}")]
    [TestCase("{\"scopes\":5}")]
    [TestCase("{\"scopes\":{\"read\":true}}")]
    [TestCase("{\"scopes\":[]}")]
    [TestCase("{\"scopes\":\"\"}")]
    [TestCase("{\"scopes\":[\"read\",5]}")]
    [TestCase("{\"scopes\":[\"read:notifications\",null]}")]
    public async Task A_token_whose_scopes_could_not_be_read_is_accepted_but_not_proven(string json)
    {
        _instance.OnJson(AppPath, json);

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        check.ScopesProven.ShouldBeFalse();
        check.Identity.ShouldNotBeNull();
        _logs.Messages.ShouldContain(message => message.Contains("scopes-not-provable", StringComparison.Ordinal));
    }

    [TestCase("{\"scopes\":[\"write\",5]}", "write")]
    [TestCase("{\"scopes\":[\"read:notifications write\"]}", "other")]
    [TestCase("{\"scopes\":\"read:notifications\\twrite\"}", "other")]
    [TestCase("{\"scopes\":\"read:notifications\\nprofile\"}", "other")]
    [TestCase("{\"scopes\":[\"read:notifications\\twrite\"]}", "other")]
    public async Task A_scope_that_is_not_read_only_stays_refused_also_when_the_rest_is_unreadable_or_oddly_separated(
        string json, string reported)
    {
        _instance.OnJson(AppPath, json);

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.WritableToken);
        check.WritableScopes.ShouldBe([reported]);
        check.ScopesProven.ShouldBeFalse();
    }

    [Test]
    public async Task A_token_whose_app_check_was_forbidden_is_accepted_but_not_proven()
    {
        _instance.Enqueue(AppPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        check.ScopesProven.ShouldBeFalse();
    }

    [Test]
    public async Task A_token_whose_app_registered_a_write_scope_is_writable_and_names_the_scopes()
    {
        _instance.OnJson(AppPath, MastodonTestJson.App("read:notifications", "write:statuses", "follow", "push", "admin:read", "write:statuses"));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.WritableToken);
        check.WritableScopes.ShouldBe(["admin:read", "follow", "push", "write:statuses"]);
        check.Identity.ShouldBeNull();
        _instance.Requests.Select(request => request.Path).ShouldBe([AppPath]);
    }

    [Test]
    public async Task A_hostile_registered_scope_string_is_reported_as_other_and_never_echoed()
    {
        _instance.OnJson(AppPath, MastodonTestJson.App("read:notifications", HostileScope));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.WritableToken);
        check.WritableScopes.ShouldBe([MastodonScopeRuleOther]);
        string.Join("|", check.WritableScopes).ShouldNotContain("marker");
    }

    [TestCase("read")]
    [TestCase("read:notifications profile")]
    [TestCase("read:notifications read:accounts")]
    public async Task Read_and_profile_registered_scopes_pass(string scopes)
    {
        _instance.OnJson(AppPath, MastodonTestJson.App(scopes.Split(' ')));

        (await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(MastodonTokenCheckKind.Valid);
    }

    [Test]
    public async Task An_app_answer_without_scopes_is_accepted_and_goes_on()
    {
        _instance.OnJson(AppPath, "{\"name\":\"distill\"}");

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        _instance.Requests.Select(request => request.Path).ShouldBe([AppPath, MePath, ListPath]);
    }

    [Test]
    public async Task A_403_on_the_app_check_is_not_provable_and_goes_on()
    {
        _instance.Enqueue(AppPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Valid);
        _logs.Messages.ShouldContain(message => message.Contains("scopes-not-provable", StringComparison.Ordinal));
    }

    [Test]
    public async Task A_403_on_the_identity_check_after_a_proven_app_check_names_profile()
    {
        _instance.Enqueue(MePath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.MissingScopes);
        check.MissingScopes.ShouldBe(["profile"]);
    }

    [Test]
    public async Task A_403_on_the_list_probe_after_a_proven_app_check_names_read_notifications()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.MissingScopes);
        check.MissingScopes.ShouldBe(["read:notifications"]);
    }

    [Test]
    public async Task Both_missing_scopes_are_named_together()
    {
        _instance.Enqueue(MePath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.MissingScopes);
        check.MissingScopes.ShouldBe(["profile", "read:notifications"]);
    }

    [Test]
    public async Task A_403_everywhere_without_a_proven_app_check_is_unavailable_not_missing_scope()
    {
        _instance.Enqueue(AppPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));
        _instance.Enqueue(MePath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.Unavailable);
        check.MissingScopes.ShouldBeEmpty();
    }

    [TestCase(AppPath)]
    [TestCase(MePath)]
    [TestCase(ListPath)]
    public async Task A_401_at_any_step_is_refused(string path)
    {
        _instance.Enqueue(path, FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));

        (await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(MastodonTokenCheckKind.Refused);
    }

    [TestCase(AppPath)]
    [TestCase(MePath)]
    [TestCase(ListPath)]
    public async Task A_429_is_rate_limited_with_the_seconds(string path)
    {
        _instance.Enqueue(path, FakeMastodonAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "17" }));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.Kind.ShouldBe(MastodonTokenCheckKind.RateLimited);
        check.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
    }

    [Test]
    public async Task A_429_without_retry_after_gets_the_default_wait()
    {
        _instance.Enqueue(AppPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));

        var check = await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        check.RetryAfterSeconds.ShouldBe(MastodonApiConstants.DefaultRetryAfterSeconds);
    }

    [TestCase(AppPath)]
    [TestCase(MePath)]
    [TestCase(ListPath)]
    public async Task A_failure_at_any_step_is_unavailable(string path)
    {
        _instance.Enqueue(path, FakeMastodonAnswer.WithStatus(HttpStatusCode.InternalServerError));

        (await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(MastodonTokenCheckKind.Unavailable);
    }

    [Test]
    public async Task A_non_numeric_account_id_is_unavailable()
    {
        _instance.OnJson(MePath, MastodonTestJson.Account("abc"));

        (await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(MastodonTokenCheckKind.Unavailable);
    }

    [Test]
    public async Task The_probe_asks_for_one_notification()
    {
        await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        var probe = _instance.RequestsFor(ListPath).Single();
        probe.Query["limit"].ShouldBe("1");
        probe.Query["types[]"].ShouldBe("mention");
        probe.Query.ContainsKey("min_id").ShouldBeFalse();
        probe.Query.ContainsKey("max_id").ShouldBeFalse();
    }

    [Test]
    public async Task The_calls_run_in_the_order_app_me_list_and_no_other_path_is_called()
    {
        await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        _instance.Requests.Select(request => request.Path).ShouldBe([AppPath, MePath, ListPath]);
        _instance.Requests.ShouldAllBe(request => request.HttpMethod == HttpMethod.Get && request.Uri.Host == Host);
    }

    [Test]
    public async Task The_log_shows_no_token_host_or_scope_text()
    {
        _instance.OnJson(AppPath, MastodonTestJson.App(HostileScope));
        _instance.Enqueue(AppPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);
        await CreateVerifier().VerifyAsync(AccountId, Host, Token, CancellationToken.None);

        var logged = string.Join("\n", _logs.AllText);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain("marker");
    }

    private const string MastodonScopeRuleOther = "other";

    private MastodonTokenVerifier CreateVerifier()
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(_instance, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MastodonApiConstants.ClientOptions);
            return http;
        });
        var client = new MastodonApiClient(factory, MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(_logs));
        return new MastodonTokenVerifier(client, new CapturingLogger<MastodonTokenVerifier>(_logs));
    }
}
