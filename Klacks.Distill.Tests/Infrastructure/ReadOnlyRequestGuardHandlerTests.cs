// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The second layer of the read-only rule on the named client: whoever builds a request through the client, a write, a path outside the
/// allow-list, a query key that is not allowed or a body is refused before the network handler sees it.
/// </summary>
[TestFixture]
public class ReadOnlyRequestGuardHandlerTests
{
    private const string Base = "https://social.example/";
    private const string ListPath = "api/v1/notifications";
    private const string AppPath = "api/v1/apps/verify_credentials";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string OwnId = "1001";

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private FakeMastodonHttpHandler _network = null!;

    [SetUp]
    public void SetUp()
    {
        _network = new FakeMastodonHttpHandler();
        _network.OnJson(ListPath, "[]");
        _network.OnJson(AppPath, MastodonTestJson.App("read:notifications"));
    }

    [TearDown]
    public void TearDown() => _network.Dispose();

    [TestCase(ListPath)]
    [TestCase("api/v1/notifications?types%5B%5D=mention&limit=10&min_id=5&max_id=9")]
    [TestCase("api/v1/notifications/77")]
    [TestCase(AppPath)]
    public async Task A_get_on_an_allowed_path_with_allowed_query_keys_reaches_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        using var response = await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None);

        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("POST")]
    [TestCase("PUT")]
    [TestCase("PATCH")]
    [TestCase("DELETE")]
    [TestCase("HEAD")]
    [TestCase("OPTIONS")]
    public async Task Any_method_but_get_is_refused_before_the_network(string method)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(new HttpMethod(method), Base + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("api/v1/statuses")]
    [TestCase("api/v1/notifications/clear")]
    [TestCase("api/v1/notifications/")]
    [TestCase("api/v1/notifications/abc")]
    [TestCase("api/v1/notifications//77")]
    [TestCase("oauth/revoke")]
    [TestCase("")]
    public async Task A_path_outside_the_allow_list_is_refused_before_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("api/v1/notifications?access_token=abc")]
    [TestCase("api/v1/notifications?limit=10&exclude_types%5B%5D=mention")]
    [TestCase("api/v1/notifications?limit=10&limit=20")]
    [TestCase("api/v1/notifications?limit=10&")]
    [TestCase("api/v1/notifications?=x")]
    public async Task A_query_key_that_is_not_allowed_or_repeated_is_refused_before_the_network(string relative)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + relative), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_get_with_a_body_is_refused_before_the_network()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);
        using var request = new HttpRequestMessage(HttpMethod.Get, Base + ListPath) { Content = new StringContent("x") };

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_second_user_of_the_named_client_cannot_post_or_reach_an_unlisted_path()
    {
        await using var provider = NamedClientProvider(MastodonApiPaths.AllowList);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(MastodonApiConstants.HttpClientName);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await client.PostAsync(Base + ListPath, new StringContent("{}")));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await client.DeleteAsync(Base + "api/v1/notifications/77"));
        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await client.GetAsync(Base + "api/v1/statuses"));

        _network.Requests.ShouldBeEmpty();
        (await client.GetAsync(Base + ListPath)).Dispose();
        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_refusal_by_the_named_client_is_a_failed_call_that_names_only_the_exception_type()
    {
        var logs = new LogCapture();
        var narrower = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ListPath)], new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal), _ => true);
        await using var provider = NamedClientProvider(narrower);
        var client = new MastodonApiClient(
            provider.GetRequiredService<IHttpClientFactory>(), MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(logs));

        var result = await client.AppScopesAsync(AccountId, "social.example", Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        _network.Requests.ShouldBeEmpty();
        var logged = string.Join("\n", logs.AllText);
        logged.ShouldContain(nameof(ReadOnlyRequestRefusedException));
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain(OwnId);
    }

    [Test]
    public async Task A_request_to_another_host_is_refused_before_sending()
    {
        var pinned = new ReadOnlyHttpAllowList(
            [new AllowedRoute(HttpMethod.Get, ListPath)],
            new Dictionary<string, Func<string, bool>>(StringComparer.Ordinal),
            host => host == "social.example");
        using var invoker = Invoker(pinned);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://other.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, Base + ListPath), CancellationToken.None)).Dispose();
        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("https://social.example:8443/")]
    [TestCase("https://social.example:80/")]
    public async Task A_request_to_a_non_default_port_is_refused(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_with_user_info_in_the_address_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://user:secret@social.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_with_a_host_header_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);
        using var request = new HttpRequestMessage(HttpMethod.Get, Base + ListPath);
        request.Headers.Host = "other.example";

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () => await invoker.SendAsync(request, CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [Test]
    public async Task A_request_on_the_explicit_default_port_still_passes()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "https://social.example:443/" + ListPath), CancellationToken.None)).Dispose();

        _network.Requests.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_plain_http_request_is_refused()
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, "http://social.example/" + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    [TestCase("https://social.example/")]
    [TestCase("https://Social.Example/")]
    [TestCase("https://bücher.example/")]
    public async Task A_mastodon_request_to_a_normalised_host_still_passes(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        (await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None)).Dispose();

        _network.Requests.Count.ShouldBe(1);
    }

    [TestCase("https://localhost/")]
    [TestCase("https://10.0.0.5/")]
    [TestCase("https://social.local/")]
    public async Task A_mastodon_request_to_a_host_the_host_rule_refuses_is_refused(string baseAddress)
    {
        using var invoker = Invoker(MastodonApiPaths.AllowList);

        await Should.ThrowAsync<ReadOnlyRequestRefusedException>(async () =>
            await invoker.SendAsync(new HttpRequestMessage(HttpMethod.Get, baseAddress + ListPath), CancellationToken.None));

        _network.Requests.ShouldBeEmpty();
    }

    private HttpMessageInvoker Invoker(ReadOnlyHttpAllowList allowList) =>
        new(new ReadOnlyRequestGuardHandler(allowList, MastodonApiPaths.QueryKeys) { InnerHandler = _network }, disposeHandler: false);

    private ServiceProvider NamedClientProvider(ReadOnlyHttpAllowList allowList)
    {
        var services = new ServiceCollection();
        services.AddNetworkHttpClient(
            MastodonApiConstants.HttpClientName, MastodonApiConstants.ClientOptions, allowList, MastodonApiPaths.QueryKeys);
        services.AddHttpClient(MastodonApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => _network);
        return services.BuildServiceProvider();
    }
}
