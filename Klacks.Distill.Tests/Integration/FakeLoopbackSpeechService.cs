// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A speech service on a real loopback port (port chosen by the system, bound to 127.0.0.1 only): it answers <c>POST
/// /v1/audio/speech</c> with a fixed WAV and <c>GET /v1/models</c> with the voice listed, and keeps the method, path, header names and
/// body of every request it received, as sent over the wire.
/// </summary>
/// <param name="app">The running web application</param>
/// <param name="received">The requests received so far</param>
/// <param name="port">The port the system chose</param>
internal sealed class FakeLoopbackSpeechService(WebApplication app, ConcurrentQueue<ReceivedSpeechRequest> received, int port) : IAsyncDisposable
{
    internal int Port => port;

    internal string Address => $"http://127.0.0.1:{port}/";

    internal IReadOnlyList<ReceivedSpeechRequest> Received => [.. received];

    internal void Clear() => received.Clear();

    internal static async Task<FakeLoopbackSpeechService> StartAsync(byte[] wav)
    {
        var builder = WebApplication.CreateSlimBuilder();
        var app = builder.Build();
        app.Urls.Add("http://127.0.0.1:0");
        var received = new ConcurrentQueue<ReceivedSpeechRequest>();
        app.Use(async (context, next) =>
        {
            using var reader = new StreamReader(context.Request.Body);
            var text = await reader.ReadToEndAsync();
            received.Enqueue(new ReceivedSpeechRequest(
                context.Request.Method,
                context.Request.Path,
                [.. context.Request.Headers.Keys],
                context.Request.Headers.Authorization.ToString(),
                text));
            await next();
        });
        app.MapPost("/v1/audio/speech", () => Results.File(wav, "audio/wav"));
        app.MapGet("/v1/models", () => Results.Json(new { data = new[] { new { id = "supertonic-3-int8" } } }));
        await app.StartAsync();
        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        return new FakeLoopbackSpeechService(app, received, new Uri(address).Port);
    }

    public async ValueTask DisposeAsync()
    {
        await app.StopAsync();
        await app.DisposeAsync();
    }
}
