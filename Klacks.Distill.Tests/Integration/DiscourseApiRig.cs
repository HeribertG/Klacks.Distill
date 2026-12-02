// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net.Http.Json;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.DiscourseAuthorisation;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The real application (real controller, handlers, authorisation service, store, clients and database) behind a signed-in HTTP client,
/// with both Discourse HTTP clients pointed at one in-memory forum (<see cref="FakeDiscourseServer"/>) and the application clock replaced
/// by a movable one, so a poll interval passes without sleeping. Nothing leaves the process.
/// </summary>
internal sealed class DiscourseApiRig : IDisposable
{
    internal const string BasePath = "/api/discourse-accounts";
    internal const string StartPath = BasePath + "/authorisations";

    private readonly DistillApiFactory _factory;
    private readonly HttpClient _client;

    private DiscourseApiRig(DistillApiFactory factory, HttpClient client, FakeDiscourseServer server, MovableClock clock)
    {
        _factory = factory;
        _client = client;
        Server = server;
        Clock = clock;
    }

    internal FakeDiscourseServer Server { get; }

    internal MovableClock Clock { get; }

    internal LogCapture Logs => _factory.Logs;

    internal IServiceProvider Services => _factory.Services;

    internal static async Task<DiscourseApiRig> CreateAsync()
    {
        var server = new FakeDiscourseServer();
        var clock = new MovableClock(DateTime.UtcNow);
        var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IDistillClock>();
            services.AddSingleton<IDistillClock>(clock);
            services.AddHttpClient(DiscourseApiConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => server);
            services.AddHttpClient(DiscourseAuthorisationConstants.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => server);
        });
        return new DiscourseApiRig(factory, await factory.CreateSignedInClientAsync(), server, clock);
    }

    internal void Advance(int seconds) => Clock.UtcNow += TimeSpan.FromSeconds(seconds);

    internal Task<HttpResponseMessage> StartAsync(object body) => _client.PostAsJsonAsync(StartPath, body);

    internal Task<HttpResponseMessage> RenewAsync(Guid accountId) =>
        _client.PostAsync($"{BasePath}/{accountId}/authorisations", content: null);

    internal Task<HttpResponseMessage> PollAsync(Guid attemptId) =>
        _client.PostAsync($"{StartPath}/{attemptId}/poll", content: null);

    internal Task<HttpResponseMessage> CancelAsync(Guid attemptId) => _client.DeleteAsync($"{StartPath}/{attemptId}");

    internal static async Task<JsonElement> BodyOfAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.Clone();

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
        Server.Close();
    }
}
