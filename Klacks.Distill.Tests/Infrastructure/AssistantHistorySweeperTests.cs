// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The daily deletion of the assistant history and of the expired action audit entries (each on its own): one sweep when the service starts, one more after each day on the injected clock, a
/// failed sweep is logged by exception type only and does not stop the service, and the service ends cleanly with the application.
/// </summary>
[TestFixture]
public class AssistantHistorySweeperTests
{
    private const int GuardSeconds = 10;
    private const string FailureMarker = "sweep-failure-marker-52c1";

    private static readonly DateTimeOffset Start = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(AssistantDefaults.HistorySweepIntervalHours);

    [Test]
    public async Task The_sweeper_runs_at_start_and_then_daily()
    {
        var swept = new SemaphoreSlim(0);
        var repository = Substitute.For<IAssistantHistoryRepository>();
        repository.DeleteExpiredAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            swept.Release();
            return Task.FromResult(0);
        });
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(repository);
        using var sweeper = new AssistantHistorySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<AssistantHistorySweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();

        time.Advance(Interval - TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        time.Advance(TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();

        await sweeper.StopAsync(CancellationToken.None);
        sweeper.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Test]
    public async Task A_failing_sweep_logs_the_exception_type_only_and_keeps_running()
    {
        var swept = new SemaphoreSlim(0);
        var repository = Substitute.For<IAssistantHistoryRepository>();
        repository.DeleteExpiredAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            swept.Release();
            return Task.FromException<int>(new InvalidOperationException(FailureMarker));
        });
        var capture = new LogCapture();
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(repository);
        using var sweeper = new AssistantHistorySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<AssistantHistorySweeper>(capture));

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
        var repository = Substitute.For<IAssistantHistoryRepository>();
        repository.DeleteExpiredAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(0));
        await using var provider = Provider(repository);
        using var sweeper = new AssistantHistorySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), new ManualTimeProvider(Start), new CapturingLogger<AssistantHistorySweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsCompleted.ShouldBeTrue();
        sweeper.ExecuteTask.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task A_failing_history_sweep_still_sweeps_the_action_audit()
    {
        var swept = new SemaphoreSlim(0);
        var repository = Substitute.For<IAssistantHistoryRepository>();
        repository.DeleteExpiredAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException<int>(new InvalidOperationException(FailureMarker)));
        var audit = Substitute.For<IAssistantActionLogRepository>();
        audit.DeleteExpiredAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            swept.Release();
            return Task.FromResult(0);
        });
        await using var provider = Provider(repository, audit);
        using var sweeper = new AssistantHistorySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), new ManualTimeProvider(Start), new CapturingLogger<AssistantHistorySweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        await sweeper.StopAsync(CancellationToken.None);

        sweeper.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    private static ServiceProvider Provider(IAssistantHistoryRepository repository, IAssistantActionLogRepository? audit = null)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => repository);
        services.AddScoped(_ => audit ?? Substitute.For<IAssistantActionLogRepository>());
        return services.BuildServiceProvider();
    }
}
