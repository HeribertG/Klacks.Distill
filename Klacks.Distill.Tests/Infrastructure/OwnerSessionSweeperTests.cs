// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The deletion of ended owner sessions: one sweep when the service starts and one more after each interval on the injected clock,
/// the cut-off is the retention period before now, a failed sweep is logged by exception type only and does not stop the service, and
/// the service ends cleanly with the application.
/// </summary>
[TestFixture]
public class OwnerSessionSweeperTests
{
    private const int GuardSeconds = 10;
    private const string FailureMarker = "sweep-failure-marker-5c1e";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(OwnerSessionDefaults.SweepIntervalHours);

    [Test]
    public async Task The_sweeper_runs_at_start_and_then_every_interval_with_the_cut_off_of_the_retention_period()
    {
        var swept = new SemaphoreSlim(0);
        var cutoffs = new List<DateTime>();
        var repository = Substitute.For<IOwnerSessionRepository>();
        repository.DeleteEndedBeforeAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lock (cutoffs)
            {
                cutoffs.Add(call.Arg<DateTime>());
            }

            swept.Release();
            return Task.FromResult(0);
        });
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(repository);
        using var sweeper = new OwnerSessionSweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<OwnerSessionSweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        time.Advance(Interval - TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        time.Advance(TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        await sweeper.StopAsync(CancellationToken.None);

        cutoffs.Count.ShouldBe(2);
        cutoffs[0].ShouldBe(Start.UtcDateTime.AddDays(-OwnerSessionDefaults.RetentionDays));
        cutoffs[1].ShouldBe((Start + Interval).UtcDateTime.AddDays(-OwnerSessionDefaults.RetentionDays));
        sweeper.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Test]
    public async Task A_failing_sweep_logs_the_exception_type_only_and_keeps_running()
    {
        var swept = new SemaphoreSlim(0);
        var repository = Substitute.For<IOwnerSessionRepository>();
        repository.DeleteEndedBeforeAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            swept.Release();
            return Task.FromException<int>(new InvalidOperationException(FailureMarker));
        });
        var capture = new LogCapture();
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(repository);
        using var sweeper = new OwnerSessionSweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<OwnerSessionSweeper>(capture));

        await sweeper.StartAsync(CancellationToken.None);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        time.Advance(Interval);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsFaulted.ShouldBeFalse();
        capture.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        capture.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        capture.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task The_sweeper_stops_cleanly_when_the_application_stops_during_the_wait()
    {
        var repository = Substitute.For<IOwnerSessionRepository>();
        repository.DeleteEndedBeforeAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
        await using var provider = Provider(repository);
        using var sweeper = new OwnerSessionSweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), new ManualTimeProvider(Start), new CapturingLogger<OwnerSessionSweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsCompleted.ShouldBeTrue();
        sweeper.ExecuteTask.IsFaulted.ShouldBeFalse();
    }

    private static ServiceProvider Provider(IOwnerSessionRepository repository)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => repository);
        return services.BuildServiceProvider();
    }
}
