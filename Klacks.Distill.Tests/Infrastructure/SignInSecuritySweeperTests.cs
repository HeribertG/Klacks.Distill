// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Background;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The sweep of the sign-in log and the brake: one sweep when the service starts and one more after each interval on the injected
/// clock, the log cut-off 180 days before now, the brake cut-off the longest window before now; a failed sweep is logged by exception
/// type only and does not stop the service.
/// </summary>
[TestFixture]
public class SignInSecuritySweeperTests
{
    private const int GuardSeconds = 10;
    private const string FailureMarker = "sign-in-sweep-failure-marker-2b8d";

    private static readonly DateTimeOffset Start = new(2026, 12, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Interval = TimeSpan.FromHours(SignInEventDefaults.SweepIntervalHours);

    [Test]
    public async Task The_sweeper_runs_at_start_and_then_every_interval_with_the_retention_and_the_window_cut_offs()
    {
        var swept = new SemaphoreSlim(0);
        var eventCutoffs = new List<DateTime>();
        var throttleCalls = new List<(DateTime Now, DateTime WindowCutoff)>();
        var events = Substitute.For<ISignInEventRepository>();
        events.DeleteOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lock (eventCutoffs)
            {
                eventCutoffs.Add(call.Arg<DateTime>());
            }

            return Task.FromResult(0);
        });
        var throttle = Substitute.For<IAuthThrottleRepository>();
        throttle.DeleteStaleAsync(Arg.Any<DateTime>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            lock (throttleCalls)
            {
                throttleCalls.Add((call.ArgAt<DateTime>(0), call.ArgAt<DateTime>(1)));
            }

            swept.Release();
            return Task.FromResult(0);
        });
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(events, throttle);
        using var sweeper = new SignInSecuritySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<SignInSecuritySweeper>(new LogCapture()));

        await sweeper.StartAsync(CancellationToken.None);
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        time.Advance(Interval - TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        time.Advance(TimeSpan.FromMinutes(1));
        (await swept.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        await sweeper.StopAsync(CancellationToken.None);

        var second = (Start + Interval).UtcDateTime;
        eventCutoffs.ShouldBe([Start.UtcDateTime.AddDays(-SignInEventDefaults.RetentionDays), second.AddDays(-SignInEventDefaults.RetentionDays)]);
        throttleCalls.ShouldBe(
        [
            (Start.UtcDateTime, Start.UtcDateTime - AuthThrottleCounters.LongestWindow),
            (second, second - AuthThrottleCounters.LongestWindow),
        ]);
        sweeper.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Test]
    public async Task A_failing_sweep_logs_the_exception_type_only_and_keeps_running()
    {
        var swept = new SemaphoreSlim(0);
        var events = Substitute.For<ISignInEventRepository>();
        events.DeleteOlderThanAsync(Arg.Any<DateTime>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            swept.Release();
            return Task.FromException<int>(new InvalidOperationException(FailureMarker));
        });
        var capture = new LogCapture();
        var time = new ManualTimeProvider(Start);
        await using var provider = Provider(events, Substitute.For<IAuthThrottleRepository>());
        using var sweeper = new SignInSecuritySweeper(
            provider.GetRequiredService<IServiceScopeFactory>(), time, new CapturingLogger<SignInSecuritySweeper>(capture));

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

    private static ServiceProvider Provider(ISignInEventRepository events, IAuthThrottleRepository throttle)
    {
        var services = new ServiceCollection();
        services.AddScoped(_ => events);
        services.AddScoped(_ => throttle);
        return services.BuildServiceProvider();
    }
}
