// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class NetworkHttpClientSetupTests
{
    private const string ClientName = "NetworkSetupTest";
    private const string Host = "social.example";
    private const string Token = "mastodon-token-marker-0123456789abcdef";
    private const string HttpClientLogCategory = "System.Net.Http.HttpClient";
    private const int TimeoutSeconds = 30;
    private const long MaxResponseBytes = 2L * 1024 * 1024;
    private const int MaxJsonDepth = 16;
    private const string ConfiguredUserAgent = "Configured.Agent";

    private static readonly Guid AccountId = Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly NetworkClientOptions Options = new(TimeoutSeconds, MaxResponseBytes, MaxJsonDepth, ConfiguredUserAgent, null);

    [Test]
    public async Task The_client_sends_the_configured_user_agent_and_accept_by_default()
    {
        var handler = new FakeMastodonHttpHandler();
        handler.OnJson("api/v1/notifications", "[]");
        var services = new ServiceCollection();
        services.AddNetworkHttpClient(ClientName, Options, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys);
        services.AddHttpClient(ClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        (await client.GetAsync($"https://{Host}/api/v1/notifications")).Dispose();

        var request = handler.Requests.Single();
        request.Headers["User-Agent"].ShouldBe(ConfiguredUserAgent);
        request.Headers["Accept"].ShouldBe("application/json");
    }

    [Test]
    public void The_setup_registers_the_options_under_the_client_name()
    {
        using var provider = new ServiceCollection()
            .AddNetworkHttpClient(ClientName, Options, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys)
            .BuildServiceProvider();

        provider.GetRequiredKeyedService<NetworkClientOptions>(ClientName).ShouldBeSameAs(Options);
        provider.GetKeyedService<NetworkClientOptions>("OtherClient").ShouldBeNull();
    }

    [Test]
    public void The_named_client_does_not_follow_redirects_has_no_cookie_jar_and_no_proxy()
    {
        using var provider = new ServiceCollection().AddNetworkHttpClient(ClientName, Options, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys)
            .BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        var sockets = handler.ShouldBeOfType<SocketsHttpHandler>();
        sockets.AllowAutoRedirect.ShouldBeFalse();
        sockets.UseCookies.ShouldBeFalse();
        sockets.UseProxy.ShouldBeFalse();
        sockets.ConnectCallback.ShouldNotBeNull();
        client.Timeout.ShouldBe(TimeSpan.FromSeconds(TimeoutSeconds));
        client.MaxResponseContentBufferSize.ShouldBe(MaxResponseBytes);
    }

    [TestCase("10.0.0.5")]
    [TestCase("169.254.169.254")]
    [TestCase("::1")]
    [TestCase("127.0.0.1")]
    public async Task A_connection_to_a_private_address_is_refused_at_connect_time(string address)
    {
        await using var provider = Provider(Resolver(IPAddress.Parse(address)), new LogCapture());

        var failure = await Should.ThrowAsync<HttpRequestException>(async () =>
        {
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);
            await client.GetAsync($"https://{Host}/api/v1/notifications");
        });

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [Test]
    public async Task A_name_that_resolves_to_a_public_and_a_private_address_is_refused()
    {
        await using var provider = Provider(Resolver(IPAddress.Parse("8.8.8.8"), IPAddress.Parse("10.0.0.5")), new LogCapture());

        var failure = await Should.ThrowAsync<HttpRequestException>(async () =>
        {
            using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);
            await client.GetAsync($"https://{Host}/api/v1/notifications");
        });

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [Test]
    public async Task Outside_the_request_the_refused_connection_is_a_failed_call_that_logs_only_the_exception_type()
    {
        var logs = new LogCapture();
        await using var provider = Provider(Resolver(IPAddress.Parse("169.254.169.254")), logs, MastodonApiConstants.HttpClientName);
        var client = new MastodonApiClient(
            provider.GetRequiredService<IHttpClientFactory>(), MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(logs));

        var result = await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Failed);
        var logged = string.Join("\n", logs.AllText);
        logged.ShouldContain(nameof(HttpRequestException));
        logged.ShouldNotContain(Host);
        logged.ShouldNotContain(Token);
        logged.ShouldNotContain("169.254");
    }

    [Test]
    public async Task The_client_registers_no_http_log_lines()
    {
        var logs = new LogCapture();
        var handler = new FakeMastodonHttpHandler();
        handler.OnJson("api/v1/apps/verify_credentials", MastodonTestJson.App("read:notifications"));
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(logs)).SetMinimumLevel(LogLevel.Trace));
        services.AddNetworkHttpClient(
            MastodonApiConstants.HttpClientName, Options, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys);
        services.AddHttpClient(MastodonApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();
        var client = new MastodonApiClient(
            provider.GetRequiredService<IHttpClientFactory>(), MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(logs));

        var result = await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None);

        result.Kind.ShouldBe(NetworkCallKind.Ok);
        handler.Requests.Count.ShouldBe(1);
        logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith(HttpClientLogCategory, StringComparison.Ordinal));
        string.Join("\n", logs.AllText).ShouldNotContain(Host);
    }

    [Test]
    public async Task A_client_request_on_the_named_client_carries_one_user_agent_and_one_accept()
    {
        var handler = new FakeMastodonHttpHandler();
        handler.OnJson("api/v1/apps/verify_credentials", MastodonTestJson.App("read:notifications"));
        var services = new ServiceCollection();
        services.AddNetworkHttpClient(
            MastodonApiConstants.HttpClientName, MastodonApiConstants.ClientOptions, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys);
        services.AddHttpClient(MastodonApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        await using var provider = services.BuildServiceProvider();
        var client = new MastodonApiClient(
            provider.GetRequiredService<IHttpClientFactory>(), MastodonApiConstants.ClientOptions,
            new CapturingLogger<MastodonApiClient>(new LogCapture()));

        (await client.AppScopesAsync(AccountId, Host, Token, CancellationToken.None)).Kind.ShouldBe(NetworkCallKind.Ok);

        var request = handler.Requests.Single();
        request.Headers["User-Agent"].ShouldBe("Klacks.Distill");
        request.Headers["Accept"].ShouldBe("application/json");
    }

    [Test]
    public async Task The_guarded_setup_uses_the_given_guard_and_keeps_every_hardening()
    {
        var guards = new List<MarkerGuard>();
        var services = new ServiceCollection();
        services.AddGuardedNetworkHttpClient(ClientName, Options, () =>
        {
            var guard = new MarkerGuard();
            guards.Add(guard);
            return guard;
        });
        await using var provider = services.BuildServiceProvider();

        provider.GetRequiredKeyedService<NetworkClientOptions>(ClientName).ShouldBeSameAs(Options);
        var chain = new List<HttpMessageHandler>();
        for (HttpMessageHandler? current = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ClientName);
             current is not null;
             current = (current as DelegatingHandler)?.InnerHandler)
        {
            chain.Add(current);
        }

        var own = chain.Where(handler => handler.GetType().Namespace?.StartsWith("Microsoft.Extensions.Http", StringComparison.Ordinal) != true).ToList();
        own[0].ShouldBeOfType<MarkerGuard>();
        own.ShouldNotContain(handler => handler is ReadOnlyRequestGuardHandler);
        var sockets = own[^1].ShouldBeOfType<SocketsHttpHandler>();
        own.Count.ShouldBe(2);
        sockets.AllowAutoRedirect.ShouldBeFalse();
        sockets.UseCookies.ShouldBeFalse();
        sockets.UseProxy.ShouldBeFalse();
        sockets.ConnectCallback.ShouldNotBeNull();

        var answers = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        services.AddHttpClient(ClientName).ConfigurePrimaryHttpMessageHandler(() => answers);
        await using var answering = services.BuildServiceProvider();
        using var client = answering.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);
        (await client.GetAsync($"https://{Host}/anything")).Dispose();

        client.Timeout.ShouldBe(TimeSpan.FromSeconds(TimeoutSeconds));
        client.MaxResponseContentBufferSize.ShouldBe(MaxResponseBytes);
        guards.ShouldContain(guard => guard.Seen == 1);
        var sent = answers.Requests.Single();
        sent.Headers.UserAgent.ToString().ShouldBe(ConfiguredUserAgent);
        sent.Headers.Accept.ToString().ShouldBe("application/json");
    }

    private static IHostAddressResolver Resolver(params IPAddress[] addresses)
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(addresses);
        return resolver;
    }

    private static ServiceProvider Provider(IHostAddressResolver resolver, LogCapture logs, string name = ClientName)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(logs)).SetMinimumLevel(LogLevel.Trace));
        services.AddSingleton(resolver);
        services.AddNetworkHttpClient(name, Options, MastodonApiPaths.AllowList, MastodonApiPaths.QueryKeys);
        return services.BuildServiceProvider();
    }

    private static IEnumerable<Exception> Causes(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException!)
        {
            yield return current;
            if (current.InnerException is null)
            {
                yield break;
            }
        }
    }

    private sealed class MarkerGuard : DelegatingHandler
    {
        internal int Seen { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Seen++;
            return base.SendAsync(request, cancellationToken);
        }
    }
}
