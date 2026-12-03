// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

[TestFixture]
public class DistillPollingServiceTests
{
    private const int FifteenMinutes = 15;
    private static readonly DateTimeOffset Start = new(2026, 12, 2, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Check = TimeSpan.FromSeconds(DistillPollingService.RecheckSeconds);

    private IDistillPipeline _pipeline = null!;
    private IPipelineRunGate _gate = null!;
    private IPipelineStartFailureRecorder _recorder = null!;
    private IPipelineStatusStore _statusStore = null!;
    private IPollingScheduleProvider _schedule = null!;
    private ManualTimeProvider _time = null!;
    private ServiceProvider _provider = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _pipeline = Substitute.For<IDistillPipeline>();
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        _gate = Substitute.For<IPipelineRunGate>();
        _recorder = Substitute.For<IPipelineStartFailureRecorder>();
        _statusStore = Substitute.For<IPipelineStatusStore>();
        _statusStore.Snapshot().Returns(new PipelineStatusSnapshot(null, null));
        _schedule = Substitute.For<IPollingScheduleProvider>();
        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(true, FifteenMinutes, false));
        _time = new ManualTimeProvider(Start);
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());
        _provider = new ServiceCollection().AddScoped(_ => _pipeline).AddScoped(_ => _schedule).BuildServiceProvider();
        _logs = new LogCapture();
    }

    [TearDown]
    public void TearDown() => _provider.Dispose();

    [Test]
    public async Task A_tick_is_skipped_and_logged_while_another_pass_runs()
    {
        _gate.TryEnter().Returns((IDisposable?)null);

        await NewService().RunPassAsync(CancellationToken.None);

        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());
        _logs.Messages.ShouldContain(message => message.Contains("skipped", StringComparison.OrdinalIgnoreCase));
    }

    [Test]
    public async Task The_pass_result_line_names_the_bulk_counters()
    {
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 7, 9, 11, 12, 13, 14));
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());

        await NewService().RunPassAsync(CancellationToken.None);

        var line = _logs.Messages.Single(message => message.StartsWith("Pipeline pass:", StringComparison.Ordinal));
        line.ShouldContain("bulk promoted 7");
        line.ShouldContain("bulk unchecked 9");
        line.ShouldContain("bulk rechecked 11");
        line.ShouldContain("bulk recheck promoted 12");
        line.ShouldContain("bulk recheck given up 13");
        line.ShouldContain("bulk recheck gone 14");
    }

    [Test]
    public async Task The_pass_result_line_names_the_cause_of_a_closed_model_gate()
    {
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(
            new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, ModelGateCause: ModelGateCauses.UsageNotRecordable));
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());

        await NewService().RunPassAsync(CancellationToken.None);

        _logs.Messages.Single(message => message.StartsWith("Pipeline pass:", StringComparison.Ordinal))
            .ShouldContain($"model gate {ModelGateCauses.UsageNotRecordable}");
    }

    [Test]
    public async Task The_pass_result_line_names_the_purge_counters()
    {
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(
            new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, NotesPurged: 21, ReferencesRemoved: 22, ReferencesBared: 23));
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());

        await NewService().RunPassAsync(CancellationToken.None);

        var line = _logs.Messages.Single(message => message.StartsWith("Pipeline pass:", StringComparison.Ordinal));
        line.ShouldContain("notes purged 21");
        line.ShouldContain("references removed 22");
        line.ShouldContain("references bared 23");
    }

    [Test]
    public async Task A_free_gate_lets_the_pass_run_and_is_released_afterwards()
    {
        var lease = Substitute.For<IDisposable>();
        _gate.TryEnter().Returns(lease);

        await NewService().RunPassAsync(CancellationToken.None);

        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());
        lease.Received(1).Dispose();
    }

    [Test]
    public async Task The_gate_is_released_when_the_pass_fails()
    {
        var lease = Substitute.For<IDisposable>();
        _gate.TryEnter().Returns(lease);
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns<Task<PipelineRunResult>>(_ => throw new InvalidOperationException());

        await NewService().RunPassAsync(CancellationToken.None);

        lease.Received(1).Dispose();
    }

    [Test]
    public async Task A_failing_pass_logs_the_exception_type_but_never_its_message()
    {
        const string Secret = "POLL-SERVER-REPLY-52ab";
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns<Task<PipelineRunResult>>(_ => throw new InvalidOperationException(Secret));

        await NewService().RunPassAsync(CancellationToken.None);

        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(Secret);
        _logs.Exceptions.ShouldBeEmpty();
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException)));
    }

    [Test]
    public async Task A_pipeline_that_cannot_be_created_is_recorded_once_logged_by_type_and_frees_the_gate()
    {
        const string Secret = "POLL-CONFIG-REPLY-91cd";
        var lease = Substitute.For<IDisposable>();
        _gate.TryEnter().Returns(lease);
        using var failing = new ServiceCollection()
            .AddScoped<IDistillPipeline>(_ => throw new InvalidOperationException(Secret)).BuildServiceProvider();
        var service = new DistillPollingService(
            failing.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new DistillOptions()),
            _gate,
            _recorder,
            _statusStore,
            _time,
            new CapturingLogger<DistillPollingService>(_logs));

        await service.RunPassAsync(CancellationToken.None);

        _recorder.Received(1).RecordFailure();
        lease.Received(1).Dispose();
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(Secret);
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException)));
    }

    [Test]
    public async Task A_pass_that_fails_inside_the_pipeline_is_left_to_the_pipeline_to_record()
    {
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns<Task<PipelineRunResult>>(_ => throw new InvalidOperationException());

        await NewService().RunPassAsync(CancellationToken.None);

        _recorder.DidNotReceive().RecordFailure();
    }

    [Test]
    public async Task A_pass_runs_right_at_the_start_when_the_reading_is_on()
    {
        await using var run = await StartAsync();

        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_next_pass_runs_one_interval_after_the_last_attempt_and_not_before()
    {
        await using var run = await StartAsync();

        await StepAsync(TimeSpan.FromMinutes(FifteenMinutes - 1));
        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());

        await StepAsync(Check + Check);
        await _pipeline.Received(2).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_new_interval_applies_at_the_next_check_without_a_restart()
    {
        await using var run = await StartAsync();

        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(true, 5, false));
        await StepAsync(TimeSpan.FromMinutes(5));

        await _pipeline.Received(2).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Switching_off_stops_the_passes_and_switching_on_again_resumes_them_without_a_restart()
    {
        await using var run = await StartAsync();
        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(false, FifteenMinutes, false));

        await StepAsync(TimeSpan.FromMinutes(FifteenMinutes * 2));
        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());

        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(true, FifteenMinutes, false));
        await StepAsync(Check);

        await _pipeline.Received(2).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task With_the_reading_off_no_pass_runs_at_the_start_either()
    {
        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(false, FifteenMinutes, false));

        await using var run = await StartAsync(expectedPasses: 0);
        await StepAsync(TimeSpan.FromMinutes(FifteenMinutes * 2));

        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task The_kill_switch_of_the_configuration_ends_the_service_before_it_reads_anything()
    {
        var service = NewService(new DistillOptions { PollingEnabled = false });

        await service.StartAsync(CancellationToken.None);
        await service.ExecuteTask!.WaitAsync(TimeSpan.FromSeconds(10));
        await service.StopAsync(CancellationToken.None);

        await _schedule.DidNotReceive().GetAsync(Arg.Any<CancellationToken>());
        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_pass_that_ended_recently_by_hand_delays_the_first_automatic_pass()
    {
        _statusStore.Snapshot().Returns(new PipelineStatusSnapshot(null, LastPassFinished(Start.UtcDateTime.AddMinutes(-2))));

        await using var run = await StartAsync(expectedPasses: 0);
        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());

        await StepAsync(TimeSpan.FromMinutes(FifteenMinutes - 3));
        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());

        await StepAsync(TimeSpan.FromMinutes(1) + Check);
        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_last_pass_that_ended_long_ago_lets_the_first_pass_run_at_once()
    {
        _statusStore.Snapshot().Returns(new PipelineStatusSnapshot(null, LastPassFinished(Start.UtcDateTime.AddMinutes(-FifteenMinutes - 1))));

        await using var run = await StartAsync();

        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_schedule_that_cannot_be_read_starts_no_pass_logs_only_the_exception_type_and_keeps_the_service_alive()
    {
        const string Secret = "SCHEDULE-DB-REPLY-77ef";
        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns<Task<EffectivePollingSchedule>>(_ => throw new InvalidOperationException(Secret));

        await using var run = await StartAsync(expectedPasses: 0);
        await StepAsync(TimeSpan.FromMinutes(FifteenMinutes));

        await _pipeline.DidNotReceive().RunOnceAsync(Arg.Any<CancellationToken>());
        run.Service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(Secret);
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException)));

        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns(new EffectivePollingSchedule(true, FifteenMinutes, false));
        await StepAsync(Check);

        await _pipeline.Received(1).RunOnceAsync(Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task An_unreadable_schedule_is_a_warning_and_is_logged_at_most_once_every_five_minutes()
    {
        _schedule.GetAsync(Arg.Any<CancellationToken>()).Returns<Task<EffectivePollingSchedule>>(_ => throw new InvalidOperationException());

        await using var run = await StartAsync(expectedPasses: 0);
        for (var check = 0; check < 8; check++)
        {
            await StepAsync(Check);
        }

        _logs.ErrorCount.ShouldBe(0);
        UnreadableWarnings().ShouldBe(1);

        await StepAsync(TimeSpan.FromMinutes(DistillPollingService.ScheduleReadWarningMinutes));

        UnreadableWarnings().ShouldBe(2);
    }

    private int UnreadableWarnings() => _logs.Messages.Count(message => message.Contains("Polling schedule could not be read"));

    private static PipelineLastPass LastPassFinished(DateTime finishedUtc) =>
        new(finishedUtc.AddMinutes(-1), finishedUtc, PipelinePassOutcome.Completed, null);

    private async Task<RunningService> StartAsync(int expectedPasses = 1, DistillOptions? options = null)
    {
        var service = NewService(options ?? new DistillOptions());
        await service.StartAsync(CancellationToken.None);
        await WaitUntilAsync(() => _time.TimersCreated >= 1);
        _pipeline.ReceivedCalls().Count().ShouldBe(expectedPasses);
        return new RunningService(service);
    }

    private async Task StepAsync(TimeSpan by)
    {
        var remaining = by;
        while (remaining > TimeSpan.Zero)
        {
            var step = remaining < Check ? remaining : Check;
            var before = _time.TimersCreated;
            _time.Advance(step);
            await WaitUntilAsync(() => _time.TimersCreated > before);
            remaining -= step;
        }
    }

    private static async Task WaitUntilAsync(Func<bool> condition)
    {
        var until = DateTime.UtcNow + TimeSpan.FromSeconds(10);
        while (!condition())
        {
            if (DateTime.UtcNow > until)
            {
                throw new TimeoutException("The polling service did not reach the expected state.");
            }

            await Task.Delay(5);
        }
    }

    private sealed class RunningService(DistillPollingService service) : IAsyncDisposable
    {
        internal DistillPollingService Service { get; } = service;

        public async ValueTask DisposeAsync() => await Service.StopAsync(CancellationToken.None);
    }

    private DistillPollingService NewService(DistillOptions? options = null) => new(
        _provider.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(options ?? new DistillOptions()),
        _gate,
        _recorder,
        _statusStore,
        _time,
        new CapturingLogger<DistillPollingService>(_logs));
}
