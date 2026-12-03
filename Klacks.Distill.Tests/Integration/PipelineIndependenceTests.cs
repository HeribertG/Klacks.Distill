// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Shouldly;
using static Klacks.Distill.Tests.Integration.OwnerNotificationTestKit;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The owner notifications are apart from the pipeline, by structure and by behaviour. A bot service that never answers (the
/// notification service is running, the send call hangs) does not delay a pipeline pass beyond a fixed margin over the same pass
/// without the service, and the send call is still hanging afterwards; a notification service whose every tick fails leaves the
/// pipeline status as the pass wrote it and keeps ticking; and no constructor of the pipeline types takes a type of the slice (a
/// reflection check with a bad sample, which also shows that the Mastodon notification types are not mistaken for the slice).
/// The pass itself is the stand-in pipeline of the other pipeline tests: the test proves that nothing of the slice is on the path of
/// a pass, not how fast a real pass is.
/// </summary>
[TestFixture]
public partial class PipelineIndependenceTests
{
    private const string RunPath = "/api/pipeline/run";
    private const string StatusPath = "/api/pipeline/status";
    private const string FailureMarker = "notification-failure-marker-6b2e";
    private const string DetectFailed = "Owner notification step Detect failed";
    private const int NoonHour = 12;
    private const int MarginMilliseconds = 2000;
    private const int LimitSeconds = 10;
    private const int WaitSeconds = 20;
    private const int PollMilliseconds = 25;
    private const int TickSeconds = 60;
    private const int MinimumFailures = 2;

    private static readonly DateTime Day = new(2026, 12, 3, NoonHour, 0, 0, DateTimeKind.Utc);

    private static readonly Type[] PipelineTypes =
    [
        typeof(DistillPipeline), typeof(StatusRecordingPipeline), typeof(PurgingPipeline), typeof(DistillPollingService),
        typeof(PipelineBackgroundStarter),
    ];

    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private DistillApiFactory? _factory;
    private HttpClient? _client;
    private TaskCompletionSource _entered = null!;
    private bool _sendReturned;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new MovableClock(Day);
        _time = new ManualTimeProvider(new DateTimeOffset(Day));
        _entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _sendReturned = false;
    }

    [TearDown]
    public void TearDown()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }

    [Test]
    public async Task A_hanging_bot_api_does_not_delay_a_pipeline_pass()
    {
        var baseline = await TimedPassAsync(withService: false);
        await StopHostAsync();
        await TestDatabase.ResetAsync();

        await StartHostAsync(withService: true, HangingBot());
        await SeedReadyChannelAsync(_factory!.Services, Day.AddHours(-1));
        await SeedUsedUpBudgetAsync(DateOnly.FromDateTime(Day));
        _clock.UtcNow = Day.AddSeconds(TickSeconds);
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await _entered.Task.WaitAsync(TimeSpan.FromSeconds(WaitSeconds));
        var hanging = await RunPassAsync();

        _sendReturned.ShouldBeFalse();
        hanging.ShouldBeLessThan(TimeSpan.FromSeconds(LimitSeconds));
        hanging.ShouldBeLessThanOrEqualTo(baseline + TimeSpan.FromMilliseconds(MarginMilliseconds));
        (await StatusAsync()).GetProperty("lastPass").GetProperty("outcome").GetString().ShouldBe("Completed");
    }

    [Test]
    public async Task A_throwing_notification_service_leaves_pipeline_status_untouched()
    {
        await StartHostAsync(withService: true, bot: null, throwingSource: true);
        await WaitForAsync(() => FailureCount() >= 1);
        var before = await StatusAsync();

        before.GetProperty("running").GetBoolean().ShouldBeFalse();
        before.GetProperty("lastPass").ValueKind.ShouldBe(JsonValueKind.Null);
        _time.Advance(TimeSpan.FromSeconds(TickSeconds));
        await WaitForAsync(() => FailureCount() >= MinimumFailures);
        await RunPassAsync();
        var after = await StatusAsync();

        after.GetProperty("lastPass").GetProperty("outcome").GetString().ShouldBe("Completed");
        after.GetProperty("running").GetBoolean().ShouldBeFalse();
        _factory!.Logs.AllText.ShouldNotContain(text => text.Contains(FailureMarker, StringComparison.Ordinal));
    }

    [Test]
    public void The_pipeline_types_do_not_depend_on_the_slice()
    {
        var offenders = PipelineTypes
            .SelectMany(type => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                .SelectMany(constructor => constructor.GetParameters())
                .Where(parameter => DependsOnSlice(parameter.ParameterType))
                .Select(parameter => $"{type.Name}({parameter.ParameterType.Name} {parameter.Name})"))
            .ToList();

        PipelineTypes.ShouldAllBe(type => type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Length > 0);
        offenders.ShouldBeEmpty();
    }

    [TestCase(typeof(OwnerNotificationDispatcher))]
    [TestCase(typeof(IOwnerNotificationChannel))]
    [TestCase(typeof(IEnumerable<IOwnerNotificationSettingsRepository>))]
    [TestCase(typeof(IBotPairingReader))]
    [TestCase(typeof(OwnerNotificationService))]
    [TestCase(typeof(Lazy<OwnerNotificationLedger>))]
    [TestCase(typeof(OwnerNotificationDetector[]))]
    public void The_dependency_check_sees_a_coupled_parameter(Type parameterType)
    {
        DependsOnSlice(parameterType).ShouldBeTrue();
    }

    [TestCase(typeof(IPipelineStatusStore))]
    [TestCase(typeof(IDistillClock))]
    [TestCase(typeof(ILogger<DistillPipeline>))]
    [TestCase(typeof(IEnumerable<IAssistantSkill>))]
    [TestCase(typeof(Klacks.Distill.Api.Infrastructure.Mastodon.MastodonNotificationMapper))]
    [TestCase(typeof(NotificationReadContext))]
    public void The_dependency_check_leaves_other_parameters_alone(Type parameterType)
    {
        DependsOnSlice(parameterType).ShouldBeFalse();
    }

    private static bool DependsOnSlice(Type type)
    {
        if (type.IsArray || type.IsByRef)
        {
            return DependsOnSlice(type.GetElementType()!);
        }

        return type.IsGenericType && type.GetGenericArguments().Any(DependsOnSlice)
            || IsSliceType(type);
    }

    private static bool IsSliceType(Type type) =>
        (type.Namespace is { } ns && ns.EndsWith(".OwnerNotifications", StringComparison.Ordinal))
        || SliceName().IsMatch(type.Name);

    [GeneratedRegex(@"\A(?:I)?(?:OwnerNotification|BotPairing|PendingBotPairing|BotIdentity|TelegramBot)")]
    private static partial Regex SliceName();

    private async Task<TimeSpan> TimedPassAsync(bool withService)
    {
        await StartHostAsync(withService, bot: null);
        return await RunPassAsync();
    }

    private async Task<TimeSpan> RunPassAsync()
    {
        var watch = Stopwatch.StartNew();
        var response = await _client!.PostAsync(RunPath, null);
        watch.Stop();
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return watch.Elapsed;
    }

    private async Task<JsonElement> StatusAsync() =>
        JsonDocument.Parse(await _client!.GetStringAsync(StatusPath)).RootElement.Clone();

    private async Task StartHostAsync(bool withService, FuncHttpMessageHandler? bot, bool throwingSource = false)
    {
        var handler = bot ?? new FuncHttpMessageHandler((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)));
        _factory = new DistillApiFactory(services =>
        {
            Overrides(_clock, handler, traceLogs: false)(services);
            services.AddScoped<IDistillPipeline>(provider => new StatusRecordingPipeline(
                new StubDistillPipeline(), provider.GetRequiredService<IPipelineStatusStore>(), provider.GetRequiredService<IDistillClock>()));
            if (throwingSource)
            {
                services.RemoveAll<IOwnerNotificationConditionSource>();
                services.AddScoped<IOwnerNotificationConditionSource>(_ => throw new InvalidOperationException(FailureMarker));
            }

            if (withService)
            {
                services.AddSingleton<IHostedService>(provider => new OwnerNotificationService(
                    provider.GetRequiredService<IServiceScopeFactory>(), _time, provider.GetRequiredService<ILogger<OwnerNotificationService>>()));
            }
        });
        _client = await _factory.CreateSignedInClientAsync();
    }

    private Task StopHostAsync()
    {
        _client?.Dispose();
        _factory?.Dispose();
        _client = null;
        _factory = null;
        return Task.CompletedTask;
    }

    private FuncHttpMessageHandler HangingBot() => new(async (_, cancellationToken) =>
    {
        _entered.TrySetResult();
        try
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }
        finally
        {
            _sendReturned = true;
        }

        return new HttpResponseMessage(HttpStatusCode.OK);
    });

    private int FailureCount() => _factory!.Logs.Messages.Count(message => message.StartsWith(DetectFailed, StringComparison.Ordinal));

    private static async Task WaitForAsync(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(WaitSeconds);
        while (!condition())
        {
            (DateTime.UtcNow < deadline).ShouldBeTrue("The expected state was not reached in time.");
            await Task.Delay(PollMilliseconds);
        }
    }
}
