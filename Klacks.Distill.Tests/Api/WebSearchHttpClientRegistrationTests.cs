// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Infrastructure.Llm;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The application itself must register the provider web search client without redirects: a redirect could carry the provider key
/// header to another host. The test resolves the handler from the real application (its own registration, not the one of
/// <see cref="LlmHttpClientSetup"/> on a collection of the test's making).
/// </summary>
[TestFixture]
public class WebSearchHttpClientRegistrationTests
{
    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_application_registers_the_web_search_client_with_a_handler_that_follows_no_redirect()
    {
        await using var factory = new DistillApiFactory(realWebSearchClient: true);

        var handler = factory.Services.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(ProviderWebSearchClient.HttpClientName);

        FollowsRedirects(handler).ShouldBeFalse();
    }

    private static bool FollowsRedirects(HttpMessageHandler handler)
    {
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        return handler switch
        {
            SocketsHttpHandler sockets => sockets.AllowAutoRedirect,
            HttpClientHandler client => client.AllowAutoRedirect,
            _ => throw new InvalidOperationException($"Unexpected primary handler {handler.GetType().Name}."),
        };
    }
}
