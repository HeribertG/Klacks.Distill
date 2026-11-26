// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class MicrosoftLoginHttpClientTests
{
    private const string ClientName = "MicrosoftLogin";
    private const int ExpectedTimeoutSeconds = 30;
    private const long ExpectedMaxResponseBytes = 65536;

    [Test]
    public void The_named_client_follows_no_redirect_and_gives_up_after_thirty_seconds()
    {
        using var provider = new ServiceCollection().AddMicrosoftLoginHttpClient().BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        handler.ShouldBeOfType<SocketsHttpHandler>().AllowAutoRedirect.ShouldBeFalse();
        client.Timeout.ShouldBe(TimeSpan.FromSeconds(ExpectedTimeoutSeconds));
    }

    [Test]
    public void The_named_client_refuses_to_buffer_an_answer_larger_than_sixty_four_kilobytes()
    {
        using var provider = new ServiceCollection().AddMicrosoftLoginHttpClient().BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(ClientName);

        client.MaxResponseContentBufferSize.ShouldBe(ExpectedMaxResponseBytes);
    }
}
