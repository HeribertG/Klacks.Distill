// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Net.Http.Json;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The named client of the owner's bot: no redirect, no cookie, no proxy, a time limit and an answer cap, a connection to a private
/// address refused at connect time, and no log line of its own (the token sits in the address).
/// </summary>
[TestFixture]
public class TelegramBotHttpClientSetupTests
{
    private const string Token = "123456789:AAEhBP0av28H-marker0123456789abcdefg";
    private const string HttpClientLogCategory = "System.Net.Http.HttpClient";

    [Test]
    public void The_client_does_not_follow_redirects_has_no_cookie_jar_and_no_proxy_and_has_a_limit_and_a_cap()
    {
        using var provider = new ServiceCollection().AddTelegramBotHttpClient().BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(TelegramBotApiContract.HttpClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(TelegramBotApiContract.HttpClientName);

        var sockets = handler.ShouldBeOfType<SocketsHttpHandler>();
        sockets.AllowAutoRedirect.ShouldBeFalse();
        sockets.UseCookies.ShouldBeFalse();
        sockets.UseProxy.ShouldBeFalse();
        sockets.ConnectCallback.ShouldNotBeNull();
        client.Timeout.ShouldBe(TimeSpan.FromSeconds(TelegramBotApiContract.SendTimeoutSeconds));
        client.MaxResponseContentBufferSize.ShouldBe(TelegramBotApiContract.MaxUpdatesResponseBytes);
    }

    [Test]
    public void The_guard_handler_is_in_the_chain()
    {
        using var provider = new ServiceCollection().AddTelegramBotHttpClient().BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(TelegramBotApiContract.HttpClientName);
        var chain = new List<HttpMessageHandler>();
        for (var current = handler; current is not null; current = (current as DelegatingHandler)?.InnerHandler)
        {
            chain.Add(current);
        }

        chain.ShouldContain(item => item is TelegramBotRequestGuardHandler);
    }

    [TestCase("10.0.0.5")]
    [TestCase("169.254.169.254")]
    [TestCase("::1")]
    [TestCase("127.0.0.1")]
    public async Task A_connection_to_a_private_address_is_refused_at_connect_time(string address)
    {
        var resolver = Substitute.For<IHostAddressResolver>();
        resolver.ResolveAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns([IPAddress.Parse(address)]);
        var services = new ServiceCollection();
        services.AddSingleton(resolver);
        services.AddTelegramBotHttpClient();
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(TelegramBotApiContract.HttpClientName);

        var failure = await Should.ThrowAsync<HttpRequestException>(async () =>
            await client.GetAsync(TelegramBotApiContract.BaseUrl + Token + "/" + TelegramBotApiContract.GetMe));

        Causes(failure).ShouldContain(cause => cause is PrivateNetworkAccessBlockedException);
    }

    [Test]
    public async Task The_client_registers_no_http_log_lines_and_the_token_is_never_logged()
    {
        var logs = new LogCapture();
        var network = new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { ok = true }) }));
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(logs)).SetMinimumLevel(LogLevel.Trace));
        services.AddTelegramBotHttpClient();
        services.AddHttpClient(TelegramBotApiContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => network);
        await using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(TelegramBotApiContract.HttpClientName);

        using var response = await client.GetAsync(TelegramBotApiContract.BaseUrl + Token + "/" + TelegramBotApiContract.GetMe);

        network.Requests.Count.ShouldBe(1);
        logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith(HttpClientLogCategory, StringComparison.Ordinal));
        string.Join("\n", logs.AllText).ShouldNotContain(Token);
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
}
