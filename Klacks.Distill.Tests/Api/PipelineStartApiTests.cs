// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class PipelineStartApiTests
{
    private const string StartPath = "/api/pipeline/start";
    private const string RunPath = "/api/pipeline/run";
    private const string StatusPath = "/api/pipeline/status";
    private const string FailureMarker = "boom-marker-4c71";
    private const string FailureLogMarker = "Background pipeline pass failed";
    private const int MaxPolls = 100;
    private const int PollDelayMilliseconds = 100;
    private const int CancellationLingerMilliseconds = 1000;

    private StubDistillPipeline _stub = null!;
    private DistillApiFactory? _factory;
    private HttpClient? _client;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [TearDown]
    public void TearDown()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [Test]
    public async Task A_background_start_answers_at_once_blocks_further_starts_and_shows_in_the_status()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await StartFactoryAsync(new StubDistillPipeline { Release = release });

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _stub.Entered.Task;

        var running = await StatusAsync();
        running.GetProperty("running").GetBoolean().ShouldBeTrue();
        running.GetProperty("lastPass").ValueKind.ShouldBe(JsonValueKind.Null);
        (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);

        release.SetResult();
        var status = await WaitForFinishedPassAsync();
        status.GetProperty("running").GetBoolean().ShouldBeFalse();
        status.GetProperty("lastPass").GetProperty("outcome").GetString().ShouldBe("Completed");
        _stub.RunCount.ShouldBe(1);
    }

    [Test]
    public async Task A_failed_background_pass_is_shown_as_failed_leaves_nothing_unobserved_and_the_next_start_works()
    {
        var unobserved = new List<Exception>();
        void OnUnobserved(object? sender, UnobservedTaskExceptionEventArgs args) => unobserved.Add(args.Exception);
        TaskScheduler.UnobservedTaskException += OnUnobserved;
        try
        {
            await StartFactoryAsync(new StubDistillPipeline { Failure = new InvalidOperationException(FailureMarker) });

            (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
            var status = await WaitForFinishedPassAsync();

            status.GetProperty("running").GetBoolean().ShouldBeFalse();
            status.GetProperty("lastPass").GetProperty("outcome").GetString().ShouldBe("Failed");
            status.GetProperty("lastPass").GetProperty("counters").ValueKind.ShouldBe(JsonValueKind.Null);
            (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
            await WaitForRunCountAsync(2);
            await WaitForFinishedPassAsync();

            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
        finally
        {
            TaskScheduler.UnobservedTaskException -= OnUnobserved;
        }

        unobserved.ShouldBeEmpty();
        _factory!.Logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        var failureLine = _factory.Logs.Messages.First(message => message.Contains(FailureLogMarker, StringComparison.Ordinal));
        failureLine.ShouldContain(nameof(InvalidOperationException));
        _factory.Logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task Of_two_simultaneous_starts_exactly_one_is_accepted()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await StartFactoryAsync(new StubDistillPipeline { Release = release });
        using var other = _factory!.CreateGuardedClient();
        await DistillApiFactory.SignInAsync(other);

        var answers = await Task.WhenAll(_client!.PostAsync(StartPath, null), other.PostAsync(StartPath, null));

        answers.Select(answer => answer.StatusCode).OrderBy(code => code).ShouldBe([HttpStatusCode.Accepted, HttpStatusCode.Conflict]);
        await _stub.Entered.Task;
        release.SetResult();
        await WaitForFinishedPassAsync();
        _stub.RunCount.ShouldBe(1);
    }

    [Test]
    public async Task A_start_while_the_timer_pass_runs_is_refused_and_works_after_it()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await StartFactoryAsync(
            new StubDistillPipeline { Release = release },
            services =>
            {
                services.Configure<DistillOptions>(options => options.PollingEnabled = true);
                services.AddHostedService<DistillPollingService>();
            });
        await _stub.Entered.Task;

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var running = await StatusAsync();
        running.GetProperty("running").GetBoolean().ShouldBeTrue();
        running.GetProperty("runningSinceUtc").ValueKind.ShouldBe(JsonValueKind.String);

        release.SetResult();
        await WaitForFinishedPassAsync();
        (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForRunCountAsync(2);
        await WaitForFinishedPassAsync();
    }

    [Test]
    public async Task The_background_pass_uses_the_application_stopping_token_not_the_request_token()
    {
        await StartFactoryAsync(new StubDistillPipeline());

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _stub.Entered.Task;

        var lifetime = _factory!.Services.GetRequiredService<IHostApplicationLifetime>();
        _stub.LastToken.ShouldBe(lifetime.ApplicationStopping);
        await WaitForFinishedPassAsync();
    }

    [Test]
    public async Task A_background_pass_with_the_real_pipeline_runs_in_its_own_scope_after_the_request_is_over()
    {
        _factory = new DistillApiFactory();
        _client = await _factory.CreateSignedInClientAsync();

        (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var status = await WaitForFinishedPassAsync();

        var lastPass = status.GetProperty("lastPass");
        lastPass.GetProperty("outcome").GetString().ShouldBe("Completed");
        lastPass.GetProperty("counters").GetProperty("fetched").GetInt32().ShouldBe(0);
    }

    [Test]
    public async Task A_pass_still_running_at_shutdown_is_cancelled_recorded_as_cancelled_and_frees_the_gate()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await StartFactoryAsync(new StubDistillPipeline
        {
            Release = release,
            CancellationLinger = TimeSpan.FromMilliseconds(CancellationLingerMilliseconds),
        });
        var store = _factory!.Services.GetRequiredService<IPipelineStatusStore>();
        var gate = _factory.Services.GetRequiredService<IPipelineRunGate>();
        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await _stub.Entered.Task;
        var logs = _factory.Logs;

        _client.Dispose();
        _client = null;
        _factory.Dispose();
        _factory = null;

        store.Snapshot().LastPass.ShouldNotBeNull().Outcome.ShouldBe(PipelinePassOutcome.Cancelled);
        store.Snapshot().RunningSinceUtc.ShouldBeNull();
        gate.IsRunning.ShouldBeFalse();
        logs.Messages.ShouldNotContain(message => message.Contains(FailureLogMarker, StringComparison.Ordinal));
    }

    private async Task StartFactoryAsync(StubDistillPipeline stub, Action<IServiceCollection>? extra = null)
    {
        _stub = stub;
        _factory = new DistillApiFactory(services =>
        {
            services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
                _stub, provider.GetRequiredService<IPipelineStatusStore>(), provider.GetRequiredService<IDistillClock>()));
            extra?.Invoke(services);
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    private async Task<JsonElement> StatusAsync() =>
        JsonDocument.Parse(await _client!.GetStringAsync(StatusPath)).RootElement.Clone();

    private async Task<JsonElement> WaitForFinishedPassAsync()
    {
        for (var poll = 0; poll < MaxPolls; poll++)
        {
            var status = await StatusAsync();
            if (!status.GetProperty("running").GetBoolean() && status.GetProperty("lastPass").ValueKind != JsonValueKind.Null)
            {
                return status;
            }

            await Task.Delay(PollDelayMilliseconds);
        }

        throw new TimeoutException("The background pass did not finish in time.");
    }

    private async Task WaitForRunCountAsync(int count)
    {
        for (var poll = 0; poll < MaxPolls && _stub.RunCount < count; poll++)
        {
            await Task.Delay(PollDelayMilliseconds);
        }

        _stub.RunCount.ShouldBe(count);
    }
}
