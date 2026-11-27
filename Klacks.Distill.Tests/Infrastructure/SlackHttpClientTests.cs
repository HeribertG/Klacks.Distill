// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Slack;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class SlackHttpClientTests
{
    private const string ClientName = "Slack";
    private const int ExpectedTimeoutSeconds = 30;
    private const long ExpectedMaxResponseBytes = 8388608;

    [Test]
    public void The_named_client_follows_no_redirect_gives_up_after_thirty_seconds_and_buffers_at_most_eight_megabytes()
    {
        using var provider = new ServiceCollection().AddSlackHttpClient().BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        handler.ShouldBeOfType<SocketsHttpHandler>().AllowAutoRedirect.ShouldBeFalse();
        client.Timeout.ShouldBe(TimeSpan.FromSeconds(ExpectedTimeoutSeconds));
        client.MaxResponseContentBufferSize.ShouldBe(ExpectedMaxResponseBytes);
    }
}
