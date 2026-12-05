// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Api.Infrastructure.Time;
using Klacks.Distill.Tests.Application;
using Klacks.Distill.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The background service that drives the notifications: one tick when it starts and one more every minute on the injected clock,
/// each tick in a new scope with detect, reconcile and dispatch as separate steps that fail on their own (logged by step and
/// exception type, never by message), a tick that is cut after its time limit, and a service that survives an invalid time zone.
/// </summary>
[TestFixture]
public class OwnerNotificationServiceTests
{
    private const int GuardSeconds = 10;
    private const int TickSeconds = 60;
    private const int PollingIntervalMinutes = 15;
    private const int TickLimitSeconds = 30;
    private const string FailureMarker = "service-failure-marker-9d41";
    private const string Token = "protected-token-blob";
    private const long ChatId = 4711004711;

    private static readonly DateTimeOffset Start = new(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);

    private ManualTimeProvider _time = null!;
    private IOwnerNotificationConditionSource _source = null!;
    private InMemoryOwnerNotificationDispatchStore _store = null!;
    private ScriptedOwnerNotificationChannel _channel = null!;
    private LogCapture _logs = null!;
    private SemaphoreSlim _detected = null!;
    private Func<IDistillClock> _clockFactory = null!;
    private ISignInEventRepository _signIns = null!;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Start);
        _detected = new SemaphoreSlim(0);
        _source = Substitute.For<IOwnerNotificationConditionSource>();
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            _detected.Release();
            return Task.FromResult<IReadOnlyList<OpenNoteDeadline>>([]);
        });
        _source.ListEnabledAccountStatesAsync(default).ReturnsForAnyArgs(
            Task.FromResult<IReadOnlyList<EnabledAccountState>>([]));
        _store = new InMemoryOwnerNotificationDispatchStore(Token, ChatId);
        _channel = new ScriptedOwnerNotificationChannel();
        _logs = new LogCapture();
        _signIns = new InMemorySignInEventRepository();
        _clockFactory = () => new DistillClock(_time, Options.Create(new DistillOptions { TimeZoneId = "Europe/Zurich" }));
    }

    [TearDown]
    public void TearDown() => _detected.Dispose();

    [Test]
    public async Task The_first_tick_runs_at_start_and_then_every_minute()
    {
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        (await _detected.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();

        _time.Advance(TimeSpan.FromSeconds(TickSeconds - 1));
        (await _detected.WaitAsync(TimeSpan.FromMilliseconds(200))).ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(1));
        await Ticked();
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await Ticked();

        await service.StopAsync(CancellationToken.None);
        service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
    }

    [Test]
    public async Task A_tick_runs_detect_then_reconcile_then_dispatch_and_sends_a_due_event()
    {
        AccountNeedsSignIn();
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        await WaitForAsync(() => _channel.Texts.Count == 1);
        await service.StopAsync(CancellationToken.None);

        _store.Rows.Count.ShouldBe(1);
        _store.Rows.Single().Kind.ShouldBe(OwnerNotificationKind.SignInLost);
        _store.Rows.Single().ReportedUtc.ShouldNotBeNull();
        _channel.Texts.Count.ShouldBe(1);
    }

    [Test]
    public async Task A_throwing_detector_does_not_stop_the_dispatch_step_or_the_next_tick()
    {
        var open = new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(),
            Kind = OwnerNotificationKind.BudgetUsedUp,
            SubjectKey = "budget:20261202",
            ConditionSinceUtc = Start.UtcDateTime.AddHours(-1),
            DueUtc = Start.UtcDateTime.AddHours(-1),
        };
        _store.Rows.Add(open);
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs(_ =>
        {
            _detected.Release();
            return Task.FromException<IReadOnlyList<OpenNoteDeadline>>(new InvalidOperationException(FailureMarker));
        });
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        await WaitForAsync(() => _channel.Texts.Count == 1);
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await Ticked();
        await service.StopAsync(CancellationToken.None);

        open.ResolvedUtc.ShouldBeNull();
        open.ReportedUtc.ShouldNotBeNull();
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
        _logs.Messages.ShouldContain(message => message.Contains("Detect", StringComparison.Ordinal) && message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        _logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_throwing_dispatch_does_not_stop_the_next_tick()
    {
        AccountNeedsSignIn();
        _channel.Answer = _ => throw new InvalidOperationException(FailureMarker);
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        await WaitForAsync(() => _logs.Messages.Any(message => message.Contains("Dispatch", StringComparison.Ordinal)));
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await Ticked();
        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
        _logs.Messages.ShouldContain(message => message.Contains("Dispatch", StringComparison.Ordinal) && message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_throwing_security_dispatch_does_not_stop_the_scheduled_dispatch()
    {
        AccountNeedsSignIn();
        var log = new SignInEvent
        {
            Id = Guid.NewGuid(),
            OccurredUtc = Start.UtcDateTime.AddMinutes(-1),
            Kind = SignInEventKind.SignIn,
            Outcome = SignInEventOutcome.Succeeded,
            Method = OwnerAuthMethod.Passkey,
        };
        _signIns = Substitute.For<ISignInEventRepository>();
        _signIns.ListAlertsSinceAsync(default, default).ReturnsForAnyArgs(Task.FromResult<IReadOnlyList<SignInEvent>>([log]));
        _signIns.ListByIdsAsync(default!, default).ReturnsForAnyArgs(
            Task.FromException<IReadOnlyList<SignInEvent>>(new InvalidOperationException(FailureMarker)));
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        await WaitForAsync(() => _channel.Texts.Count == 1);
        await service.StopAsync(CancellationToken.None);

        _store.Rows.Single(row => row.Kind == OwnerNotificationKind.SignInLost).ReportedUtc.ShouldNotBeNull();
        _store.Rows.Single(row => row.Kind == OwnerNotificationKind.Security).ReportedUtc.ShouldBeNull();
        _logs.Messages.ShouldContain(message => message.Contains("SecurityDispatch", StringComparison.Ordinal)
            && message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
    }

    [Test]
    public async Task A_detect_step_that_uses_up_the_tick_budget_does_not_cut_the_dispatch_step()
    {
        _store.Rows.Add(new OwnerNotificationEvent
        {
            Id = Guid.NewGuid(),
            Kind = OwnerNotificationKind.BudgetUsedUp,
            SubjectKey = "budget:20261202",
            ConditionSinceUtc = Start.UtcDateTime.AddHours(-1),
            DueUtc = Start.UtcDateTime.AddHours(-1),
        });
        _source.ListOpenDeadlinesAsync(default, default, default, default).ReturnsForAnyArgs(async call =>
        {
            _detected.Release();
            await Task.Delay(Timeout.Infinite, call.ArgAt<CancellationToken>(3));
            return (IReadOnlyList<OpenNoteDeadline>)[];
        });
        while (await _detected.WaitAsync(0))
        {
        }

        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        _time.Advance(TimeSpan.FromSeconds(TickLimitSeconds));
        await WaitForAsync(() => _channel.Texts.Count == 1);
        await service.StopAsync(CancellationToken.None);

        _logs.Messages.ShouldContain(message => message.Contains("Detect", StringComparison.Ordinal) && message.Contains("CanceledException", StringComparison.Ordinal));
        _store.Rows.Single().ReportedUtc.ShouldNotBeNull();
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task The_dispatch_step_has_its_own_budget_and_is_cut_after_it()
    {
        AccountNeedsSignIn();
        var delivering = new SemaphoreSlim(0);
        _channel.Answer = async token =>
        {
            delivering.Release();
            await Task.Delay(Timeout.Infinite, token);
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null);
        };
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        (await delivering.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        _time.Advance(TimeSpan.FromSeconds(TickLimitSeconds));
        await WaitForAsync(() => _logs.Messages.Any(message => message.Contains("Dispatch", StringComparison.Ordinal)));
        await service.StopAsync(CancellationToken.None);

        _logs.Messages.ShouldContain(message => message.Contains("Dispatch", StringComparison.Ordinal) && message.Contains("CanceledException", StringComparison.Ordinal));
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task A_scope_factory_that_throws_is_logged_by_type_and_the_next_tick_still_runs()
    {
        var calls = 0;
        var factory = Substitute.For<IServiceScopeFactory>();
        factory.CreateScope().Returns(_ =>
        {
            calls++;
            throw new InvalidOperationException(FailureMarker);
        });
        using var service = new OwnerNotificationService(factory, _time, new CapturingLogger<OwnerNotificationService>(_logs));

        await service.StartAsync(CancellationToken.None);
        await WaitForAsync(() => calls == 1);
        await WaitForAsync(() => _logs.Messages.Count >= 1);
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await WaitForAsync(() => calls == 2);

        service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        _logs.Exceptions.ShouldBeEmpty();
        await service.StopAsync(CancellationToken.None);
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task A_scope_that_throws_on_dispose_is_logged_by_type_and_the_next_tick_still_runs()
    {
        var calls = 0;
        await using var provider = Provider();
        var real = provider.GetRequiredService<IServiceScopeFactory>();
        var factory = Substitute.For<IServiceScopeFactory>();
        factory.CreateScope().Returns(_ =>
        {
            calls++;
            var realScope = real.CreateScope();
            var scope = Substitute.For<IServiceScope, IAsyncDisposable>();
            scope.ServiceProvider.Returns(realScope.ServiceProvider);
            ((IAsyncDisposable)scope).DisposeAsync().Returns(_ =>
            {
                realScope.Dispose();
                throw new InvalidOperationException(FailureMarker);
            });
            return scope;
        });
        using var service = new OwnerNotificationService(factory, _time, new CapturingLogger<OwnerNotificationService>(_logs));

        await service.StartAsync(CancellationToken.None);
        await WaitForAsync(() => calls == 1);
        await WaitForAsync(() => _logs.Messages.Any(message => message.Contains(nameof(InvalidOperationException), StringComparison.Ordinal)));
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await WaitForAsync(() => calls == 2);

        service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        _logs.Messages.ShouldNotContain(message => message.Contains("Detect", StringComparison.Ordinal));
        _logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
        await service.StopAsync(CancellationToken.None);
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task An_invalid_time_zone_is_logged_by_type_and_the_service_keeps_running()
    {
        _clockFactory = () => new DistillClock(_time, Options.Create(new DistillOptions { TimeZoneId = "No/Such_Zone" }));
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await WaitForAsync(() => _logs.Messages.Count >= 2);
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await WaitForAsync(() => _logs.Messages.Count >= 4);

        service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        _logs.Messages.ShouldContain(message => message.Contains(nameof(TimeZoneNotFoundException), StringComparison.Ordinal));
        _logs.Exceptions.ShouldBeEmpty();
        await service.StopAsync(CancellationToken.None);
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task A_hanging_channel_is_cut_by_the_tick_time_limit()
    {
        AccountNeedsSignIn();
        var delivering = new SemaphoreSlim(0);
        _channel.Answer = async token =>
        {
            delivering.Release();
            await Task.Delay(Timeout.Infinite, token);
            return new OwnerNotificationDelivery(OwnerNotificationDeliveryOutcome.Delivered, null);
        };
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        (await delivering.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();
        _time.Advance(TimeSpan.FromSeconds(TickLimitSeconds));
        await WaitForAsync(() => _logs.Messages.Any(message => message.Contains("Dispatch", StringComparison.Ordinal)));
        _time.Advance(TimeSpan.FromSeconds(TickLimitSeconds));
        await Ticked();

        service.ExecuteTask!.IsCompleted.ShouldBeFalse();
        await service.StopAsync(CancellationToken.None);
        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    [Test]
    public async Task The_service_stops_cleanly_when_the_application_stops_during_the_wait()
    {
        await using var provider = Provider();
        using var service = Service(provider);

        await service.StartAsync(CancellationToken.None);
        await Ticked();
        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsCompleted.ShouldBeTrue();
        service.ExecuteTask.IsFaulted.ShouldBeFalse();
    }

    private void AccountNeedsSignIn() =>
        _source.ListEnabledAccountStatesAsync(default).ReturnsForAnyArgs(
            Task.FromResult<IReadOnlyList<EnabledAccountState>>(
                [new EnabledAccountState(Guid.NewGuid(), SourceKind.Imap, true, null, null)]));

    private async Task Ticked() => (await _detected.WaitAsync(TimeSpan.FromSeconds(GuardSeconds))).ShouldBeTrue();

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(GuardSeconds);
        while (!condition())
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("The expected state was not reached in time.");
            await Task.Delay(20);
        }
    }

    private OwnerNotificationService Service(ServiceProvider provider) =>
        new(provider.GetRequiredService<IServiceScopeFactory>(), _time, new CapturingLogger<OwnerNotificationService>(_logs));

    private ServiceProvider Provider()
    {
        var services = new ServiceCollection();
        services.AddSingleton(_source);
        services.AddSingleton<IOwnerNotificationEventRepository>(_store);
        services.AddSingleton<IOwnerNotificationSettingsRepository>(_store);
        services.AddSingleton<IOwnerNotificationChannel>(_channel);
        services.AddSingleton<ISecurityAlertRepository>(_store);
        services.AddSingleton(_signIns);
        services.AddSingleton(Options.Create(new DeploymentOptions()));
        services.AddSingleton<IDistillClock>(_ => _clockFactory());
        services.AddSingleton(PollingOff());
        services.AddSingleton(Substitute.For<ILlmUsageReader>());
        services.AddSingleton<IDistillSettingsProvider>(new FixedDistillSettingsProvider(new EffectiveDistillSettings("en", 0, StartGreetingMode.Model)));
        services.AddSingleton(new UsageRecordingBreaker());
        services.AddSingleton(NewStatus());
        services.AddSingleton(new OwnerNotificationTestGate(_time));
        services.AddSingleton<TimeProvider>(_time);
        services.AddSingleton<ILogger<OwnerNotificationLedger>>(new CapturingLogger<OwnerNotificationLedger>(_logs));
        services.AddSingleton<ILogger<OwnerNotificationDispatcher>>(new CapturingLogger<OwnerNotificationDispatcher>(_logs));
        services.AddScoped<OwnerNotificationDetector>();
        services.AddScoped<OwnerNotificationLedger>();
        services.AddScoped<OwnerNotificationDispatcher>();
        services.AddScoped<SecurityAlertDetector>();
        return services.BuildServiceProvider();
    }

    private static IPollingScheduleProvider PollingOff()
    {
        var provider = Substitute.For<IPollingScheduleProvider>();
        provider.GetAsync(default).ReturnsForAnyArgs(new EffectivePollingSchedule(false, PollingIntervalMinutes, false));
        return provider;
    }

    private static IPipelineStatusStore NewStatus()
    {
        var status = Substitute.For<IPipelineStatusStore>();
        status.Snapshot().Returns(new PipelineStatusSnapshot(null, null));
        return status;
    }
}
