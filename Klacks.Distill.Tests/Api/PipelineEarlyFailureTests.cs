// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Klacks.Distill.Tests.Api;

[TestFixture]
public class PipelineEarlyFailureTests
{
    private const string StartPath = "/api/pipeline/start";
    private const string RunPath = "/api/pipeline/run";
    private const string StatusPath = "/api/pipeline/status";
    private const string UnknownTimeZone = "Nowhere/Invalid-Zone";
    private const string FailureMarker = "early-boom-marker-7d20";
    private const string FailureLogMarker = "Background pipeline pass failed";
    private const int MaxPolls = 100;
    private const int PollDelayMilliseconds = 100;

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
    public async Task A_background_start_with_an_invalid_time_zone_is_recorded_as_failed_and_the_next_start_is_accepted()
    {
        await StartFactoryAsync(services => services.Configure<DistillOptions>(options => options.TimeZoneId = UnknownTimeZone));
        var before = DateTimeOffset.UtcNow;

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var status = await WaitForFinishedPassAsync();

        AssertFailedBefore(status, before);
        _factory!.Logs.Messages.ShouldContain(message => message.Contains(FailureLogMarker) && message.Contains(nameof(TimeZoneNotFoundException)));
        (await _client.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await WaitForFinishedPassAsync()).GetProperty("running").GetBoolean().ShouldBeFalse();
    }

    [Test]
    public async Task A_background_start_whose_pipeline_cannot_be_created_is_recorded_as_failed_without_the_error_text()
    {
        await StartFactoryAsync(services => services.AddScoped<IDistillPipeline>(_ => throw new InvalidOperationException(FailureMarker)));
        var before = DateTimeOffset.UtcNow;

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var status = await WaitForFinishedPassAsync();

        AssertFailedBefore(status, before);
        _factory!.Logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        _factory.Logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_timer_pass_whose_pipeline_cannot_be_created_is_recorded_as_failed()
    {
        var before = DateTimeOffset.UtcNow;
        await StartFactoryAsync(services =>
        {
            services.AddScoped<IDistillPipeline>(_ => throw new InvalidOperationException(FailureMarker));
            services.Configure<DistillOptions>(options => options.PollingEnabled = true);
            services.AddHostedService<DistillPollingService>();
        });

        var status = await WaitForFinishedPassAsync();

        AssertFailedBefore(status, before);
    }

    [Test]
    public async Task A_run_request_whose_pipeline_cannot_be_created_answers_500_records_the_failure_and_frees_the_gate()
    {
        await StartFactoryAsync(services => services.AddScoped<IDistillPipeline>(_ => throw new InvalidOperationException(FailureMarker)));
        var before = DateTimeOffset.UtcNow;

        (await _client!.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        AssertFailedBefore(await StatusAsync(), before);
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
    }

    [Test]
    public async Task A_pass_that_fails_inside_the_pipeline_is_recorded_exactly_once()
    {
        var store = new CountingPipelineStatusStore();
        var stub = new StubDistillPipeline { Failure = new InvalidOperationException(FailureMarker) };
        await StartFactoryAsync(services =>
        {
            services.AddSingleton<IPipelineStatusStore>(store);
            services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
                stub, provider.GetRequiredService<IPipelineStatusStore>(), provider.GetRequiredService<IDistillClock>()));
        });

        (await _client!.PostAsync(StartPath, null)).StatusCode.ShouldBe(HttpStatusCode.Accepted);
        await WaitForFinishedPassAsync();
        (await _client.PostAsync(RunPath, null)).StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        store.EndCount.ShouldBe(2);
    }

    private static void AssertFailedBefore(JsonElement status, DateTimeOffset before)
    {
        var lastPass = status.GetProperty("lastPass");
        status.GetProperty("running").GetBoolean().ShouldBeFalse();
        lastPass.GetProperty("outcome").GetString().ShouldBe("Failed");
        lastPass.GetProperty("counters").ValueKind.ShouldBe(JsonValueKind.Null);
        lastPass.GetProperty("startedUtc").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(before);
        lastPass.GetProperty("finishedUtc").GetDateTimeOffset().ShouldBeGreaterThanOrEqualTo(lastPass.GetProperty("startedUtc").GetDateTimeOffset());
    }

    private async Task StartFactoryAsync(Action<IServiceCollection> overrides)
    {
        _factory = new DistillApiFactory(overrides);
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

        throw new TimeoutException("The pass did not finish in time.");
    }
}
