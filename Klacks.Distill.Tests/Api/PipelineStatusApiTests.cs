// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class PipelineStatusApiTests
{
    private const string StatusPath = "/api/pipeline/status";
    private const string RunPath = "/api/pipeline/run";
    private const int Fetched = 5;

    private static readonly string[] StatusProperties = ["running", "runningSinceUtc", "lastPass", "pollingEnabled", "pollIntervalMinutes"];

    private StubDistillPipeline _stub = null!;
    private DistillApiFactory _factory = null!;
    private HttpClient _client = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _stub = new StubDistillPipeline { Result = new PipelineRunResult(Fetched, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0) };
        _factory = NewFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    [TearDown]
    public void TearDown()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Test]
    public async Task Before_any_pass_nothing_runs_and_no_last_pass_is_known()
    {
        var status = await StatusAsync();

        status.EnumerateObject().Select(property => property.Name).ShouldBe(StatusProperties, ignoreOrder: true);
        status.GetProperty("running").GetBoolean().ShouldBeFalse();
        status.GetProperty("runningSinceUtc").ValueKind.ShouldBe(JsonValueKind.Null);
        status.GetProperty("lastPass").ValueKind.ShouldBe(JsonValueKind.Null);
        status.GetProperty("pollingEnabled").GetBoolean().ShouldBeFalse();
        status.GetProperty("pollIntervalMinutes").GetInt32().ShouldBeGreaterThanOrEqualTo(1);
    }

    [Test]
    public async Task After_a_pass_the_status_shows_it_completed_with_its_counters()
    {
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        var status = await StatusAsync();

        status.GetProperty("running").GetBoolean().ShouldBeFalse();
        var lastPass = status.GetProperty("lastPass");
        lastPass.GetProperty("outcome").GetString().ShouldBe("Completed");
        lastPass.GetProperty("counters").GetProperty("fetched").GetInt32().ShouldBe(Fetched);
    }

    [Test]
    public async Task A_clean_pass_names_no_model_gate_cause()
    {
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await StatusAsync()).GetProperty("lastPass").GetProperty("counters").GetProperty("modelGateCause").ValueKind
            .ShouldBe(JsonValueKind.Null);
    }

    [Test]
    public async Task A_pass_whose_usage_could_not_be_stored_names_the_cause_in_its_counters()
    {
        await RecreateWithAsync(new StubDistillPipeline { Result = _stub.Result with { ModelGateCause = ModelGateCauses.UsageNotRecordable } });

        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);

        (await StatusAsync()).GetProperty("lastPass").GetProperty("counters").GetProperty("modelGateCause").GetString()
            .ShouldBe(ModelGateCauses.UsageNotRecordable);
    }

    [Test]
    public async Task While_the_gate_is_held_by_someone_else_the_status_says_running_and_a_run_is_refused()
    {
        var gate = _factory.Services.GetRequiredService<IPipelineRunGate>();
        var lease = gate.TryEnter();

        (await StatusAsync()).GetProperty("running").GetBoolean().ShouldBeTrue();
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        lease!.Dispose();
        (await StatusAsync()).GetProperty("running").GetBoolean().ShouldBeFalse();
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Test]
    public async Task A_synchronous_run_is_visible_in_the_status_while_it_runs()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await RecreateWithAsync(new StubDistillPipeline { Release = release, Result = _stub.Result });

        var run = _client.PostAsync(RunPath, null);
        await _stub.Entered.Task;

        var running = await StatusAsync();
        running.GetProperty("running").GetBoolean().ShouldBeTrue();
        running.GetProperty("runningSinceUtc").ValueKind.ShouldBe(JsonValueKind.String);
        running.GetProperty("lastPass").ValueKind.ShouldBe(JsonValueKind.Null);

        release.SetResult();
        (await run).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await StatusAsync()).GetProperty("running").GetBoolean().ShouldBeFalse();
    }

    private DistillApiFactory NewFactory() =>
        new(services => services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
            _stub, provider.GetRequiredService<IPipelineStatusStore>(), provider.GetRequiredService<IDistillClock>())));

    private async Task RecreateWithAsync(StubDistillPipeline stub)
    {
        _client.Dispose();
        _factory.Dispose();
        _stub = stub;
        _factory = NewFactory();
        _client = await _factory.CreateSignedInClientAsync();
    }

    private async Task<JsonElement> StatusAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync(StatusPath)).RootElement.Clone();
}
