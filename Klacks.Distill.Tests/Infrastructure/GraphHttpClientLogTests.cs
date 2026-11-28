// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Graph;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// Through the real registration of the Graph client (only its primary handler is replaced), no log line at any level carries the
/// request address, the Message-ID, the token or the link, and the client writes no HTTP log lines at all (decision D14, fact F6).
/// </summary>
[TestFixture]
public class GraphHttpClientLogTests
{
    private const string AccessToken = "graph-access-marker-9c0d";
    private const string MessageId = "<log-scan-marker@example.org>";
    private const string WebLink = "https://outlook.live.com/owa/?ItemID=weblink-marker&exvsurl=1&viewmodel=ReadMessageItem";
    private const string HttpClientLogCategory = "System.Net.Http.HttpClient";

    [Test]
    public async Task The_real_graph_client_registration_logs_nothing_of_the_request()
    {
        var logs = new LogCapture();
        var handler = new FakeGraphHttpHandler(HttpStatusCode.OK, FakeGraphHttpHandler.Answer(WebLink));
        await using var provider = Provider(handler, logs);

        var result = await provider.GetRequiredService<MicrosoftGraphMailClient>().FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(GraphWebLinkLookupKind.Found);
        handler.Uris.Count.ShouldBe(1);
        string.Join("\n", logs.AllText).ShouldNotContain("marker");
        logs.Entries.ShouldNotContain(entry => entry.Category.StartsWith(HttpClientLogCategory, StringComparison.Ordinal));
    }

    [Test]
    public async Task The_real_graph_client_registration_has_the_timeout_and_the_answer_cap()
    {
        await using var provider = Provider(new FakeGraphHttpHandler(HttpStatusCode.OK, "{}"), new LogCapture());

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(GraphApiConstants.HttpClientName);

        client.Timeout.ShouldBe(TimeSpan.FromSeconds(GraphApiConstants.HttpTimeoutSeconds));
        client.MaxResponseContentBufferSize.ShouldBe(GraphApiConstants.MaxResponseBytes);
    }

    [Test]
    public async Task An_answer_over_the_size_cap_is_refused()
    {
        var oversized = FakeGraphHttpHandler.Answer(WebLink + new string('a', (int)GraphApiConstants.MaxResponseBytes));
        await using var provider = Provider(new FakeGraphHttpHandler(HttpStatusCode.OK, oversized), new LogCapture());

        var result = await provider.GetRequiredService<MicrosoftGraphMailClient>().FindWebLinkAsync(AccessToken, MessageId, CancellationToken.None);

        result.Kind.ShouldBe(GraphWebLinkLookupKind.Unavailable);
    }

    [Test]
    public void The_real_graph_client_registration_follows_no_redirect()
    {
        using var provider = new ServiceCollection().AddMicrosoftGraphHttpClient().BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(GraphApiConstants.HttpClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        handler.ShouldBeOfType<SocketsHttpHandler>().AllowAutoRedirect.ShouldBeFalse();
    }

    private static ServiceProvider Provider(FakeGraphHttpHandler handler, LogCapture logs)
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(new CapturingLoggerProvider(logs)).SetMinimumLevel(LogLevel.Trace));
        services.AddMicrosoftGraphHttpClient();
        services.AddHttpClient(GraphApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => handler);
        services.AddSingleton<MicrosoftGraphMailClient>();
        return services.BuildServiceProvider();
    }
}
