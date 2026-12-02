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
/// Runs the client against the fake instance on a test host; nothing leaves the process. Every failing call also checks that no
/// token, host, id or message text reaches the log.
/// </summary>
[TestFixture]
public class MastodonApiClientTests
{
    private const string Host = "social.example";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string TextMarker = "message-text-marker-7b8c";
    private const string OwnId = "1001";
    private const string AppPath = "api/v1/apps/verify_credentials";
    private const string MePath = "api/v1/accounts/verify_credentials";
    private const string ListPath = "api/v1/notifications";
    private const string OnePath = "api/v1/notifications/77";
    private const int PageLimit = 25;
    private const int RetryAfterSeconds = 17;
    private const int TwoMegabytes = 2 * 1024 * 1024;
    private const int DeclaredSmallLength = 100;
    private const int BodyTimeoutMilliseconds = 200;
    private const int StalledBodyTestLimitMilliseconds = 5000;

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeMastodonHttpHandler _instance = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _instance = new FakeMastodonHttpHandler();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _instance.Dispose();

    [Test]
    public async Task Each_call_is_a_get_with_a_bearer_header_and_no_body()
    {
        ScriptAll();
        var client = CreateClient();

        await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None);
        await client.VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None);
        await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);
        await client.GetNotificationAsync(AccountId, Host, Token, "77", OwnId, CancellationToken.None);

        _instance.Requests.Select(request => request.Path).ShouldBe([AppPath, MePath, ListPath, OnePath]);
        foreach (var request in _instance.Requests)
        {
            request.HttpMethod.ShouldBe(HttpMethod.Get);
            request.Uri.Scheme.ShouldBe(Uri.UriSchemeHttps);
            request.Uri.Host.ShouldBe(Host);
            request.AuthorizationScheme.ShouldBe("Bearer");
            request.AuthorizationParameter.ShouldBe(Token);
            request.Headers["Accept"].ShouldBe("application/json");
            request.Body.ShouldBeEmpty();
        }
    }

    [Test]
    public async Task Each_call_sends_the_fixed_user_agent_and_no_other_identifying_header()
    {
        ScriptAll();
        var client = CreateClient();

        await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None);
        await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        foreach (var request in _instance.Requests)
        {
            request.Headers["User-Agent"].ShouldBe("Klacks.Distill");
            request.Headers.Keys.OrderBy(name => name, StringComparer.OrdinalIgnoreCase)
                .ShouldBe(["Accept", "Authorization", "User-Agent"], ignoreOrder: true);
        }
    }

    [Test]
    public async Task The_list_request_asks_for_mentions_only_and_the_given_limit()
    {
        ScriptAll();

        await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        var request = _instance.Requests.Single();
        request.Query["types[]"].ShouldBe("mention");
        request.Query["limit"].ShouldBe("25");
        request.Query.Keys.OrderBy(key => key, StringComparer.Ordinal).ShouldBe(["limit", "types[]"]);
    }

    [Test]
    public async Task Min_id_and_max_id_are_sent_only_when_they_are_ids()
    {
        ScriptAll();
        var client = CreateClient();

        await client.ListMentionsAsync(AccountId, Host, Token, "100", null, OwnId, PageLimit, CancellationToken.None);
        await client.ListMentionsAsync(AccountId, Host, Token, null, "200", OwnId, PageLimit, CancellationToken.None);

        _instance.Requests[0].Query["min_id"].ShouldBe("100");
        _instance.Requests[0].Query.ContainsKey("max_id").ShouldBeFalse();
        _instance.Requests[1].Query["max_id"].ShouldBe("200");
        _instance.Requests[1].Query.ContainsKey("min_id").ShouldBeFalse();
    }

    [TestCase("abc")]
    [TestCase("0123")]
    [TestCase("1 or 1")]
    [TestCase("12&limit=999")]
    [TestCase("")]
    public async Task A_non_id_min_id_is_failed_without_sending(string badId)
    {
        ScriptAll();
        var client = CreateClient();

        (await client.ListMentionsAsync(AccountId, Host, Token, badId, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
        (await client.ListMentionsAsync(AccountId, Host, Token, null, badId, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
        (await client.GetNotificationAsync(AccountId, Host, Token, badId, OwnId, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);

        _instance.Requests.ShouldBeEmpty();
    }

    [TestCase("Social.Example")]
    [TestCase("social.example/")]
    [TestCase("https://social.example")]
    [TestCase("social.example:8443")]
    [TestCase("localhost")]
    [TestCase("10.0.0.1")]
    [TestCase("")]
    public async Task A_host_the_rule_would_change_is_failed_without_sending(string host)
    {
        ScriptAll();
        var client = CreateClient();

        (await client.AppScopesAsync(AccountId, host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.VerifyAccountAsync(AccountId, host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListMentionsAsync(AccountId, host, Token, null, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
        (await client.GetNotificationAsync(AccountId, host, Token, "77", OwnId, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);

        _instance.Requests.ShouldBeEmpty();
        _logs.Messages.ShouldContain(message => message.Contains("invalid-host", StringComparison.Ordinal));
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_null_host_is_failed_without_sending_and_without_an_exception()
    {
        ScriptAll();
        var client = CreateClient();

        (await client.AppScopesAsync(AccountId, null!, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.VerifyAccountAsync(AccountId, null!, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.ListMentionsAsync(AccountId, null!, Token, null, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
        (await client.GetNotificationAsync(AccountId, null!, Token, "77", OwnId, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);

        _instance.Requests.ShouldBeEmpty();
    }

    [TestCase("short")]
    [TestCase("has an inner space in it 12345")]
    [TestCase("tab\tinside-the-token-123456")]
    [TestCase("new\nline-inside-the-token-1234")]
    [TestCase("non-ascii-ä-in-the-token-1234")]
    [TestCase("")]
    public async Task A_malformed_token_is_sign_in_required_without_sending(string token)
    {
        ScriptAll();
        var client = CreateClient();

        (await client.AppScopesAsync(AccountId, Host, token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.SignInRequired);
        (await client.ListMentionsAsync(AccountId, Host, token, null, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.SignInRequired);

        _instance.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task The_token_is_never_in_the_uri_or_the_query()
    {
        ScriptAll();
        var client = CreateClient();

        await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None);
        await client.VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None);
        await client.ListMentionsAsync(AccountId, Host, Token, "100", null, OwnId, PageLimit, CancellationToken.None);
        await client.GetNotificationAsync(AccountId, Host, Token, "77", OwnId, CancellationToken.None);

        foreach (var request in _instance.Requests)
        {
            request.Uri.AbsoluteUri.ShouldNotContain(Token);
            request.Body.ShouldNotContain(Token);
        }
    }

    [Test]
    public async Task A_token_with_surrounding_spaces_is_sent_trimmed()
    {
        ScriptAll();

        await CreateClient().AppScopesAsync(AccountId, Host, $"  {Token}  ", CancellationToken.None);

        _instance.Requests.Single().AuthorizationParameter.ShouldBe(Token);
    }

    [Test]
    public async Task A_401_is_sign_in_required()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.SignInRequired);
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_403_is_forbidden_and_is_not_called_missing_scope()
    {
        _instance.Enqueue(MePath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden));

        var result = await CreateClient().VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Forbidden);
    }

    [Test]
    public async Task A_403_with_www_authenticate_insufficient_scope_is_only_forbidden()
    {
        var headers = new Dictionary<string, string>
        {
            ["WWW-Authenticate"] = "Bearer realm=\"Doorkeeper\", error=\"insufficient_scope\", error_description=\"The request requires higher privileges\"",
        };
        _instance.Enqueue(MePath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Forbidden, headers));

        var result = await CreateClient().VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Forbidden);
    }

    [Test]
    public async Task A_404_on_one_is_gone_and_on_list_is_failed()
    {
        var client = CreateClient();

        (await client.GetNotificationAsync(AccountId, Host, Token, "77", OwnId, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Gone);
        (await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
        (await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_429_is_rate_limited_and_carries_a_numeric_retry_after()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(
            HttpStatusCode.TooManyRequests, new Dictionary<string, string> { ["Retry-After"] = "17" }));
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.TooManyRequests));
        var client = CreateClient();

        var first = await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);
        var second = await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        first.Kind.ShouldBe(NetworkCallKind.RateLimited);
        first.RetryAfterSeconds.ShouldBe(RetryAfterSeconds);
        second.Kind.ShouldBe(NetworkCallKind.RateLimited);
        second.RetryAfterSeconds.ShouldBeNull();
    }

    [Test]
    public async Task A_200_with_remaining_zero_is_ok_and_marks_the_result_as_limit_reached()
    {
        var notification = MastodonTestJson.Notification("77");
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Json(
            MastodonTestJson.List(notification), new Dictionary<string, string> { ["X-RateLimit-Remaining"] = "0" }));
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Json(
            MastodonTestJson.List(notification), new Dictionary<string, string> { ["X-RateLimit-Remaining"] = "42" }));
        var client = CreateClient();

        var limited = await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);
        var open = await client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        limited.Kind.ShouldBe(NetworkCallKind.Ok);
        limited.LimitReached.ShouldBeTrue();
        limited.Value!.Items.Single().Id.ShouldBe("77");
        open.LimitReached.ShouldBeFalse();
    }

    [Test]
    public async Task A_redirect_is_failed_and_is_not_followed()
    {
        _instance.On(ListPath, _ => FakeMastodonAnswer.WithStatus(
            HttpStatusCode.Found, new Dictionary<string, string> { ["Location"] = "http://127.0.0.1/api/v1/notifications" }));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _instance.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_non_json_answer_is_failed()
    {
        _instance.Enqueue(MePath, new FakeMastodonAnswer(HttpStatusCode.OK, "<html></html>", "text/html"));
        _instance.Enqueue(MePath, FakeMastodonAnswer.Json("this is not json"));

        var client = CreateClient();

        (await client.VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
        (await client.VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task An_answer_over_two_megabytes_is_too_large()
    {
        _instance.OnJson(ListPath, "[" + new string(' ', TwoMegabytes) + "]");

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task A_streamed_answer_of_unknown_length_over_two_megabytes_is_too_large_by_the_streamed_cap()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new GeneratedStream(TwoMegabytes + 1)));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task An_answer_whose_content_length_understates_the_body_is_too_large_by_the_streamed_cap()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new GeneratedStream(TwoMegabytes + 1), declaredLength: DeclaredSmallLength));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task A_streamed_answer_of_unknown_length_within_the_cap_is_read()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new GeneratedStream(TwoMegabytes)));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        result.Value!.RawCount.ShouldBe(0);
    }

    [Test]
    public async Task An_answer_with_a_content_length_over_the_cap_is_too_large_before_any_body_is_read()
    {
        var read = false;
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new ProbeStream(() => read = true), declaredLength: TwoMegabytes + 1));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.TooLarge);
        read.ShouldBeFalse();
    }

    [Test]
    public async Task An_answer_nested_deeper_than_the_limit_is_too_large()
    {
        _instance.OnJson(ListPath, NestedArrays(MastodonDefaults.MaxJsonDepth + 1));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.TooLarge);
    }

    [Test]
    public async Task An_answer_nested_exactly_to_the_limit_is_still_read()
    {
        _instance.OnJson(ListPath, NestedArrays(MastodonDefaults.MaxJsonDepth));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
    }

    [Test]
    public async Task A_syntax_error_in_a_deeply_nested_answer_is_failed_not_too_large()
    {
        _instance.OnJson(ListPath, string.Concat(Enumerable.Repeat("[", MastodonDefaults.MaxJsonDepth + 1)) + "]");

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_wrong_media_type_over_two_megabytes_is_failed_not_too_large()
    {
        _instance.Enqueue(ListPath, new FakeMastodonAnswer(HttpStatusCode.OK, new string(' ', TwoMegabytes + 1), "text/html"));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_body_that_stalls_after_the_headers_is_failed_after_the_client_timeout_and_not_waited_for_ever()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new StalledStream()));
        var client = CreateClient(TimeSpan.FromMilliseconds(BodyTimeoutMilliseconds));

        var call = client.ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);
        var finished = await Task.WhenAny(call, Task.Delay(StalledBodyTestLimitMilliseconds));

        finished.ShouldBe(call, "the read of a stalled body must end by itself after the client timeout");
        var result = await call;
        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _instance.Requests.Count.ShouldBe(1);
        _logs.Messages.ShouldNotContain(message => message.Contains(Token, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_caller_cancellation_during_a_stalled_body_still_propagates()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Streamed(() => new StalledStream()));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(BodyTimeoutMilliseconds));

        var call = CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, cancellation.Token);
        var finished = await Task.WhenAny(call, Task.Delay(StalledBodyTestLimitMilliseconds));

        finished.ShouldBe(call);
        await Should.ThrowAsync<OperationCanceledException>(async () => await call);
    }

    [Test]
    public async Task A_network_exception_is_failed_and_the_log_names_only_the_exception_type()
    {
        _instance.On(ListPath, _ => throw new HttpRequestException($"failed to connect to {Host} with {Token} and {TextMarker}"));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _logs.Messages.ShouldContain(message => message.Contains(nameof(HttpRequestException), StringComparison.Ordinal));
        LogShowsNoSecret();
    }

    [Test]
    public async Task A_cancellation_by_the_caller_propagates()
    {
        ScriptAll();
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();

        await Should.ThrowAsync<OperationCanceledException>(
            async () => await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, cancellation.Token));
    }

    [Test]
    public async Task The_link_header_is_ignored()
    {
        _instance.On(ListPath, _ => FakeMastodonAnswer.Json(
            MastodonTestJson.List(MastodonTestJson.Notification("77")),
            new Dictionary<string, string> { ["Link"] = "<http://127.0.0.1/api/v1/notifications?max_id=5>; rel=\"next\"" }));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        _instance.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task An_app_answer_without_a_scopes_member_gives_an_empty_list()
    {
        _instance.OnJson(AppPath, "{\"name\":\"distill\"}");

        var result = await CreateClient().AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        result.Value!.Names.ShouldBeEmpty();
        result.Value.Complete.ShouldBeFalse();
    }

    [TestCase("{\"scopes\":null}")]
    [TestCase("{\"scopes\":5}")]
    [TestCase("{\"scopes\":true}")]
    [TestCase("{\"scopes\":{\"read\":true}}")]
    public async Task An_app_answer_with_a_scopes_member_of_another_type_gives_an_incomplete_empty_list(string json)
    {
        _instance.OnJson(AppPath, json);

        var result = await CreateClient().AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        result.Value!.Names.ShouldBeEmpty();
        result.Value.Complete.ShouldBeFalse();
    }

    [Test]
    public async Task An_app_answer_with_a_non_string_element_in_the_scopes_array_is_incomplete_but_keeps_the_strings()
    {
        _instance.OnJson(AppPath, "{\"scopes\":[\"read\",5,null]}");

        var result = await CreateClient().AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Value!.Names.ShouldBe(["read"]);
        result.Value.Complete.ShouldBeFalse();
    }

    [Test]
    public async Task An_app_answer_with_an_empty_scopes_array_is_complete_and_empty()
    {
        _instance.OnJson(AppPath, "{\"scopes\":[]}");

        var result = await CreateClient().AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Value!.Names.ShouldBeEmpty();
        result.Value.Complete.ShouldBeTrue();
    }

    [Test]
    public async Task An_app_answer_with_scopes_as_an_array_or_as_a_string_gives_the_scopes()
    {
        _instance.Enqueue(AppPath, FakeMastodonAnswer.Json(MastodonTestJson.App("read:notifications", "profile")));
        _instance.Enqueue(AppPath, FakeMastodonAnswer.Json("{\"scopes\":\"read:notifications profile\"}"));
        var client = CreateClient();

        var fromArray = (await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None)).Value!;
        var fromString = (await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None)).Value!;

        fromArray.Names.ShouldBe(["read:notifications", "profile"]);
        fromString.Names.ShouldBe(["read:notifications", "profile"]);
        fromArray.Complete.ShouldBeTrue();
        fromString.Complete.ShouldBeTrue();
    }

    [Test]
    public async Task The_account_check_gives_the_cleaned_identity()
    {
        _instance.OnJson(MePath, MastodonTestJson.Account("1001", "owner", "Owner Name"));

        var result = await CreateClient().VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        result.Value!.AccountId.ShouldBe("1001");
        result.Value.Acct.ShouldBe("owner");
        result.Value.DisplayName.ShouldBe("Owner Name");
    }

    [TestCase("abc", "owner")]
    [TestCase("", "owner")]
    [TestCase("1001", "")]
    public async Task An_account_answer_without_a_usable_id_or_acct_is_failed(string id, string acct)
    {
        _instance.OnJson(MePath, MastodonTestJson.Account(id, acct));

        (await CreateClient().VerifyAccountAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task A_list_answer_maps_the_mentions_and_counts_what_it_skips_and_drops()
    {
        _instance.OnJson(ListPath, MastodonTestJson.List(
            MastodonTestJson.Notification("90", content: $"<p>{TextMarker}</p>"),
            MastodonTestJson.Notification("95", type: "favourite"),
            MastodonTestJson.Notification("abc"),
            MastodonTestJson.Notification("100", accountId: OwnId),
            MastodonTestJson.Notification("85", visibility: "direct")));

        var result = await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None);

        var page = result.Value!;
        page.RawCount.ShouldBe(5);
        page.Dropped.ShouldBe(1);
        page.Items.Select(item => item.Id).ShouldBe(["90", "85"]);
        page.OldestId.ShouldBe("85");
        page.NewestId.ShouldBe("100");
        page.Items[0].Text.ShouldBe(TextMarker);
    }

    [Test]
    public async Task A_list_answer_that_is_not_an_array_is_failed()
    {
        _instance.OnJson(ListPath, "{\"error\":\"x\"}");

        (await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None)).Kind
            .ShouldBe(NetworkCallKind.Failed);
    }

    [Test]
    public async Task An_empty_list_answer_is_an_empty_page_without_ids()
    {
        _instance.OnJson(ListPath, "[]");

        var page = (await CreateClient().ListMentionsAsync(AccountId, Host, Token, null, null, OwnId, PageLimit, CancellationToken.None)).Value!;

        page.RawCount.ShouldBe(0);
        page.Items.ShouldBeEmpty();
        page.OldestId.ShouldBeNull();
        page.NewestId.ShouldBeNull();
    }

    [Test]
    public async Task One_notification_is_read_by_its_id_and_a_noise_type_is_gone()
    {
        _instance.Enqueue(OnePath, FakeMastodonAnswer.Json(MastodonTestJson.Notification("77", content: $"<p>{TextMarker}</p>")));
        _instance.Enqueue(OnePath, FakeMastodonAnswer.Json(MastodonTestJson.Notification("77", type: "favourite")));
        var client = CreateClient();

        var found = await client.GetNotificationAsync(AccountId, Host, Token, "77", OwnId, CancellationToken.None);
        var noise = await client.GetNotificationAsync(AccountId, Host, Token, "77", OwnId, CancellationToken.None);

        found.Kind.ShouldBe(NetworkCallKind.Ok);
        found.Value!.Text.ShouldBe(TextMarker);
        noise.Kind.ShouldBe(NetworkCallKind.Gone);
    }

    [Test]
    public async Task A_failing_call_logs_the_route_the_account_and_the_kind_but_no_secret()
    {
        _instance.Enqueue(ListPath, FakeMastodonAnswer.Json(MastodonTestJson.List(MastodonTestJson.Notification("77", content: $"<p>{TextMarker}</p>"))));
        _instance.Enqueue(ListPath, FakeMastodonAnswer.WithStatus(HttpStatusCode.Unauthorized));
        var client = CreateClient();

        await client.ListMentionsAsync(AccountId, Host, Token, "5", null, OwnId, PageLimit, CancellationToken.None);
        await client.ListMentionsAsync(AccountId, Host, Token, "5", null, OwnId, PageLimit, CancellationToken.None);

        _logs.Messages.Single().ShouldContain("list");
        _logs.Messages.Single().ShouldContain(AccountId.ToString());
        _logs.Messages.Single().ShouldContain(nameof(NetworkCallKind.SignInRequired));
        LogShowsNoSecret();
    }

    private MastodonApiClient CreateClient(TimeSpan? timeout = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var client = new HttpClient(_instance, disposeHandler: false) { Timeout = timeout ?? Timeout.InfiniteTimeSpan };
            NetworkHttpClientSetup.ApplyDefaultHeaders(client, MastodonApiConstants.ClientOptions);
            return client;
        });
        return new MastodonApiClient(factory, MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(_logs));
    }

    private void ScriptAll()
    {
        _instance.OnJson(AppPath, MastodonTestJson.App("read:notifications", "profile"));
        _instance.OnJson(MePath, MastodonTestJson.Account());
        _instance.OnJson(ListPath, MastodonTestJson.List(MastodonTestJson.Notification("77")));
        _instance.OnJson(OnePath, MastodonTestJson.Notification("77"));
    }

    private static string NestedArrays(int depth) =>
        string.Concat(Enumerable.Repeat("[", depth)) + string.Concat(Enumerable.Repeat("]", depth));

    private void LogShowsNoSecret()
    {
        var logged = string.Join("\n", _logs.AllText);
        foreach (var secret in new[] { Token, TextMarker, Host })
        {
            logged.ShouldNotContain(secret);
        }
    }
}
