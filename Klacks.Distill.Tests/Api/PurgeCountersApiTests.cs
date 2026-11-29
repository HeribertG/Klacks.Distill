// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

/// <summary>
/// The run page's figures: the three purge counters travel with the other counters of a pass, in the answer of a manual run and in
/// the status of the last pass.
/// </summary>
[TestFixture]
public class PurgeCountersApiTests
{
    private const string RunPath = "/api/pipeline/run";
    private const string StatusPath = "/api/pipeline/status";

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task A_manual_run_and_the_status_show_what_the_purge_did()
    {
        var stub = new StubDistillPipeline
        {
            Result = new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, Notified: 0, NotesPurged: 5, ReferencesRemoved: 3, ReferencesBared: 2, ServiceWarnings: 4, ServiceUnverified: 6),
        };
        await using var factory = new DistillApiFactory(services => services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
            stub, provider.GetRequiredService<IPipelineStatusStore>(), provider.GetRequiredService<IDistillClock>())));
        using var client = await factory.CreateSignedInClientAsync();

        var run = await client.PostAsync(RunPath, content: null);

        run.StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertCounters(JsonDocument.Parse(await run.Content.ReadAsStringAsync()).RootElement);
        var status = JsonDocument.Parse(await client.GetStringAsync(StatusPath)).RootElement;
        AssertCounters(status.GetProperty("lastPass").GetProperty("counters"));
    }

    private static void AssertCounters(JsonElement counters)
    {
        counters.GetProperty("notesPurged").GetInt32().ShouldBe(5);
        counters.GetProperty("referencesRemoved").GetInt32().ShouldBe(3);
        counters.GetProperty("referencesBared").GetInt32().ShouldBe(2);
        counters.GetProperty("serviceWarnings").GetInt32().ShouldBe(4);
        counters.GetProperty("serviceUnverified").GetInt32().ShouldBe(6);
    }
}
