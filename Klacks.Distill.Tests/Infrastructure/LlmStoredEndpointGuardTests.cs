// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Application;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The three clients that call the endpoint the owner stored for an AI provider (model calls, model update, provider web search): a
/// server installation (the internet mode) refuses a connection to a private, loopback, link-local or reserved address at connect
/// time unless the owner approved that address for the port, and follows the server's own proxy configuration (a destination behind
/// the proxy is checked before the request is sent); the local mode connects as before, so a model on the own computer or in the
/// own network keeps working.
/// </summary>
[TestFixture]
public class LlmStoredEndpointGuardTests
{
    private const int RefusalLimitMilliseconds = 5000;
    private const int NoRefusalLimitMilliseconds = 300;

    private const string EndpointHost = "llm.example.org";

    private static readonly string[] ClientNames =
        [LlmProviderFactory.HttpClientName, LlmModelEndpointClient.HttpClientName, ProviderWebSearchClient.HttpClientName];

    private static IEnumerable<TestCaseData> BlockedTargets()
    {
        foreach (var name in ClientNames)
        {
            foreach (var address in new[] { "127.0.0.1", "10.0.0.5", "192.168.1.20", "169.254.169.254", "::1", "fd00::1", "::ffff:10.0.0.5" })
            {
                yield return new TestCaseData(name, address).SetArgDisplayNames(name, address);
            }
        }
    }

    [TestCaseSource(nameof(BlockedTargets))]
    public async Task In_the_internet_mode_a_private_address_is_refused_at_connect_time(string clientName, string address)
    {
        await using var provider = Provider(DeploymentMode.Internet, Resolving(IPAddress.Parse(address)));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync($"https://{EndpointHost}/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_an_address_literal_of_this_machine_is_refused_too(string clientName)
    {
        await using var provider = Provider(DeploymentMode.Internet, new DnsHostAddressResolver());
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync("http://127.0.0.1:11434/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_a_name_that_leads_to_a_public_and_a_private_address_is_refused(string clientName)
    {
        await using var provider = Provider(DeploymentMode.Internet, Resolving(IPAddress.Parse("8.8.8.8"), IPAddress.Parse("10.0.0.5")));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync($"https://{EndpointHost}/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_the_client_has_the_connect_guard_the_servers_proxy_configuration_and_follows_no_redirect(
        string clientName)
    {
        var proxy = new WebProxy("http://proxy.office.example:3128");
        await using var provider = Provider(DeploymentMode.Internet, Resolving(IPAddress.Parse("8.8.8.8")), proxy: proxy);
        await using var withoutOverride = Provider(DeploymentMode.Internet, Resolving(IPAddress.Parse("8.8.8.8")), systemProxy: true);

        var handler = Primary(provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(clientName));
        var systemHandler = Primary(withoutOverride.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(clientName));

        handler.ConnectCallback.ShouldNotBeNull();
        handler.UseProxy.ShouldBeTrue();
        handler.Proxy.ShouldBeSameAs(proxy);
        handler.AllowAutoRedirect.ShouldBeFalse();
        handler.PooledConnectionLifetime.ShouldBe(TimeSpan.FromMinutes(2));
        systemHandler.UseProxy.ShouldBeTrue();
        systemHandler.Proxy.ShouldBeSameAs(HttpClient.DefaultProxy);
    }

    [Test]
    public void The_servers_own_proxy_configuration_is_the_one_of_the_proxy_environment_variables() =>
        new SystemOutboundProxySource().Proxy.ShouldBeSameAs(HttpClient.DefaultProxy);

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_an_approved_address_of_this_machine_is_connected_to_on_the_approved_port_only(string clientName)
    {
        using var model = new RequestLineListener(HttpStatusCode.OK);
        using var other = new RequestLineListener(HttpStatusCode.OK);
        await using var provider = Provider(DeploymentMode.Internet, new DnsHostAddressResolver());
        provider.GetRequiredService<ApprovedPrivateDestinations>()
            .Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "127.0.0.1/32", Port = model.Port }]);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        var answer = await client.GetAsync($"http://127.0.0.1:{model.Port}/v1/models");
        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync($"http://127.0.0.1:{other.Port}/v1/models"));

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        model.RequestLines.ShouldBe(["GET /v1/models HTTP/1.1"]);
        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
        other.RequestLines.ShouldBeEmpty();
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_a_removed_approval_refuses_the_next_client(string clientName)
    {
        using var model = new RequestLineListener(HttpStatusCode.OK);
        await using var provider = Provider(DeploymentMode.Internet, new DnsHostAddressResolver());
        var approvals = provider.GetRequiredService<ApprovedPrivateDestinations>();
        approvals.Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "127.0.0.1/32", Port = model.Port }]);
        using (var first = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName))
        {
            (await first.GetAsync($"http://127.0.0.1:{model.Port}/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        approvals.Replace([]);
        using var second = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);
        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await second.GetAsync($"http://127.0.0.1:{model.Port}/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
        model.RequestLines.Count.ShouldBe(1);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_a_request_goes_through_the_servers_proxy_which_may_have_a_private_address(string clientName)
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.OK);
        await using var provider = Provider(
            DeploymentMode.Internet, new NamedHostAddressResolver(), proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        var answer = await client.GetAsync("http://llm.example.invalid/v1/models");

        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        proxyServer.RequestLines.ShouldBe(["GET http://llm.example.invalid/v1/models HTTP/1.1"]);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_internet_mode_an_encrypted_request_asks_the_servers_proxy_for_a_tunnel_to_the_destination(string clientName)
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.BadGateway);
        await using var provider = Provider(
            DeploymentMode.Internet, new NamedHostAddressResolver(), proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(clientName);

        await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync("https://llm.example.invalid/v1/models"));

        proxyServer.RequestLines.ShouldBe(["CONNECT llm.example.invalid:443 HTTP/1.1"]);
    }

    [TestCase("http://10.0.0.5/v1/models")]
    [TestCase("https://10.0.0.5/v1/models")]
    [TestCase("http://169.254.169.254/latest/meta-data/")]
    [TestCase("https://intranet.office.example/v1/models")]
    public async Task In_the_internet_mode_a_private_destination_is_refused_before_the_proxy_is_asked(string url)
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.OK);
        var resolver = new NamedHostAddressResolver();
        resolver.Names["intranet.office.example"] = [IPAddress.Parse("192.168.7.7")];
        await using var provider = Provider(DeploymentMode.Internet, resolver, proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(LlmProviderFactory.HttpClientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync(url));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
        proxyServer.RequestLines.ShouldBeEmpty();
    }

    [Test]
    public async Task In_the_internet_mode_an_approved_private_destination_goes_through_the_proxy()
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.OK);
        await using var provider = Provider(
            DeploymentMode.Internet, new NamedHostAddressResolver(), proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        provider.GetRequiredService<ApprovedPrivateDestinations>()
            .Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "10.0.0.0/24", Port = 11434 }]);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(LlmProviderFactory.HttpClientName);

        (await client.GetAsync("http://10.0.0.5:11434/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);

        proxyServer.RequestLines.ShouldBe(["GET http://10.0.0.5:11434/v1/models HTTP/1.1"]);
    }

    [TestCaseSource(nameof(ClientNames))]
    public async Task In_the_local_mode_the_client_connects_as_before(string clientName)
    {
        await using var provider = Provider(DeploymentMode.Local, Resolving(IPAddress.Parse("10.0.0.5")));

        var handler = Primary(provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(clientName));

        handler.ConnectCallback.ShouldBeNull();
        handler.AllowAutoRedirect.ShouldBeFalse();
    }

    [Test]
    public async Task The_discovery_client_goes_through_the_servers_proxy_and_refuses_what_is_private_or_unknown_here_whatever_is_approved()
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.OK);
        var resolver = new NamedHostAddressResolver();
        resolver.Names["api.example.org"] = [IPAddress.Parse("203.0.113.9")];
        resolver.Names["intranet.office.example"] = [IPAddress.Parse("10.0.0.5")];
        await using var provider = Provider(DeploymentMode.Internet, resolver, proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        provider.GetRequiredService<ApprovedPrivateDestinations>()
            .Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "10.0.0.0/24" }]);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderConnectivityProbe.HttpClientName);

        (await client.GetAsync("http://api.example.org/v1/models")).StatusCode.ShouldBe(HttpStatusCode.OK);
        foreach (var url in new[]
                 {
                     "http://10.0.0.5/v1/models", "http://intranet.office.example/v1/models", "http://only-the-proxy-knows.example/v1/models",
                 })
        {
            var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync(url));
            Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException, url);
        }

        proxyServer.RequestLines.ShouldBe(["GET http://api.example.org/v1/models HTTP/1.1"]);
    }

    [Test]
    public async Task In_the_local_mode_the_discovery_client_does_not_look_up_a_destination_behind_a_proxy_and_refuses_a_private_proxy_as_before()
    {
        using var proxyServer = new RequestLineListener(HttpStatusCode.OK);
        var resolver = Resolving(IPAddress.Loopback);
        await using var provider = Provider(DeploymentMode.Local, resolver, proxy: new WebProxy($"http://127.0.0.1:{proxyServer.Port}"));
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderConnectivityProbe.HttpClientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(
            async () => await client.GetAsync("http://only-the-proxy-knows.example/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
        await resolver.DidNotReceive().ResolveAsync("only-the-proxy-knows.example", Arg.Any<CancellationToken>());
        await resolver.Received().ResolveAsync("127.0.0.1", Arg.Any<CancellationToken>());
        proxyServer.RequestLines.ShouldBeEmpty();
    }

    [TestCase(DeploymentMode.Internet, true)]
    [TestCase(DeploymentMode.Local, false)]
    public async Task The_discovery_client_refuses_a_public_address_of_the_server_itself_in_the_internet_mode_only(
        DeploymentMode mode, bool refused)
    {
        var services = new ServiceCollection();
        services.Configure<DeploymentOptions>(options => options.Mode = mode);
        services.AddSingleton(Resolving(IPAddress.Parse("203.0.113.40")));
        services.AddSingleton<ILocalAddressSource>(new FixedLocalAddressSource("203.0.113.40"));
        services.AddSingleton<IOutboundProxySource>(new FixedOutboundProxySource(new WebProxy()));
        services.AddLlmDiscoveryHttpClient();
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderConnectivityProbe.HttpClientName);
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(refused ? RefusalLimitMilliseconds : NoRefusalLimitMilliseconds));
        Exception? failure = null;

        try
        {
            await client.GetAsync("http://same.server.example/v1/models", limit.Token);
        }
        catch (Exception exception)
        {
            failure = exception;
        }

        (failure is not null && Causes(failure).Any(cause => cause is PrivateNetworkAccessBlockedException)).ShouldBe(refused);
    }

    [Test]
    public async Task The_discovery_client_without_a_proxy_refuses_an_approved_private_address()
    {
        using var listener = new RequestLineListener(HttpStatusCode.OK);
        await using var provider = Provider(DeploymentMode.Internet, new DnsHostAddressResolver());
        provider.GetRequiredService<ApprovedPrivateDestinations>()
            .Replace([new ApprovedPrivateDestination { Id = Guid.NewGuid(), Network = "127.0.0.1/32", Port = listener.Port }]);
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ProviderConnectivityProbe.HttpClientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () => await client.GetAsync($"http://127.0.0.1:{listener.Port}/v1/models"));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
        listener.RequestLines.ShouldBeEmpty();
    }

    private static ServiceProvider Provider(
        DeploymentMode mode, IHostAddressResolver resolver, IWebProxy? proxy = null, bool systemProxy = false)
    {
        var services = new ServiceCollection();
        services.Configure<DeploymentOptions>(options => options.Mode = mode);
        services.AddSingleton(resolver);
        services.AddSingleton<ILocalAddressSource>(new FixedLocalAddressSource());
        services.AddSingleton<ApprovedPrivateDestinations>();
        services.AddSingleton<IPrivateDestinationApprovals>(provider => provider.GetRequiredService<ApprovedPrivateDestinations>());
        if (!systemProxy)
        {
            services.AddSingleton<IOutboundProxySource>(new FixedOutboundProxySource(proxy ?? new WebProxy()));
        }

        services.AddLlmHttpClient().AddLlmSyncHttpClient().AddLlmWebSearchHttpClient().AddLlmDiscoveryHttpClient();
        return services.BuildServiceProvider();
    }

    private static IHostAddressResolver Resolving(params IPAddress[] addresses)
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(addresses);
        return resolver;
    }

    private static SocketsHttpHandler Primary(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return (SocketsHttpHandler)handler;
    }

    private static IEnumerable<Exception> Causes(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            yield return current;
        }
    }
}
