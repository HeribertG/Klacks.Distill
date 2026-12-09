// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Tests.Application;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Infrastructure;

/// <summary>
/// The background service that installs the speech models by itself, on a hand-moved clock: it starts a pass at once, tries again after
/// a failure (the speech service not up yet) with a growing wait and ends once the models are ready; with speech switched off it looks
/// again later; a pass that throws counts as failed and is logged by exception type only; stopping the application ends it quietly.
/// </summary>
[TestFixture]
public class SpeechModelInstallServiceTests
{
    private const string SecretMarker = "service-words-marker-5c2e";

    private static readonly DateTimeOffset Now = new(2026, 12, 9, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan WaitLimit = TimeSpan.FromSeconds(10);

    private ManualTimeProvider _time = null!;
    private FakeSpeechSettingsRepository _repository = null!;
    private ILocalSpeechModelsClient _client = null!;
    private SpeechModelInstallStatus _status = null!;
    private LogCapture _logs = null!;
    private ServiceProvider _provider = null!;
    private SpeechModelInstallService _service = null!;
    private int _listCalls;

    [SetUp]
    public void SetUp()
    {
        _time = new ManualTimeProvider(Now);
        _repository = new FakeSpeechSettingsRepository();
        _client = Substitute.For<ILocalSpeechModelsClient>();
        _client.InstallAsync(default!, default!, default).ReturnsForAnyArgs((SpeechFailureKind?)null);
        _status = new SpeechModelInstallStatus();
        _logs = new LogCapture();
        _listCalls = 0;
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(new LoggerFactory([new CapturingLoggerProvider(_logs)]));
        services.AddSingleton(typeof(ILogger<>), typeof(Logger<>));
        services.AddSingleton<ISpeechSettingsRepository>(_repository);
        services.AddSingleton(TestSpeechTarget.Create());
        services.AddSingleton(_client);
        services.AddSingleton(_status);
        services.AddScoped<SpeechModelInstaller>();
        _provider = services.BuildServiceProvider();
        _service = new SpeechModelInstallService(
            _provider.GetRequiredService<IServiceScopeFactory>(), _status, _time, new CapturingLogger<SpeechModelInstallService>(_logs));
    }

    [TearDown]
    public async Task TearDown()
    {
        await _service.StopAsync(CancellationToken.None);
        _service.Dispose();
        await _provider.DisposeAsync();
    }

    [Test]
    public async Task A_service_that_is_not_up_yet_is_asked_again_with_a_growing_wait_until_the_models_are_installed()
    {
        ListAnswers(null, null, new HashSet<string>(StringComparer.Ordinal));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(1);
        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);

        var secondWait = _time.NextTimerCreated();
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.FirstRetrySeconds - 1));
        _listCalls.ShouldBe(1);
        _time.Advance(TimeSpan.FromSeconds(1));
        await secondWait.WaitAsync(WaitLimit);
        _listCalls.ShouldBe(2);

        _time.Advance(SpeechModelInstallRules.RetryDelay(2) - TimeSpan.FromSeconds(1));
        _listCalls.ShouldBe(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await _service.ExecuteTask!.WaitAsync(WaitLimit);

        _listCalls.ShouldBe(3);
        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Recognition, Arg.Any<CancellationToken>());
        await _client.Received(1).InstallAsync(Arg.Any<string>(), SpeechModelIds.Voice, Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task Models_that_are_there_end_the_service_after_one_pass_without_installing()
    {
        ListAnswers(new HashSet<string>(SpeechModelIds.All, StringComparer.Ordinal));

        await _service.StartAsync(CancellationToken.None);
        await _service.ExecuteTask!.WaitAsync(WaitLimit);

        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.DidNotReceiveWithAnyArgs().InstallAsync(default!, default!, default);
        _time.TimersCreated.ShouldBe(0);
    }

    [Test]
    public async Task With_speech_off_nothing_is_installed_and_it_looks_again_later()
    {
        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.None };
        ListAnswers(new HashSet<string>(StringComparer.Ordinal));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        _status.Current.ShouldBe(SpeechModelInstallState.NotNeeded);
        _listCalls.ShouldBe(0);

        _repository.Stored = new SpeechSetting { Engine = SpeechEngine.LocalStt };
        _time.Advance(TimeSpan.FromSeconds(SpeechModelInstallRules.RecheckWhileOffSeconds));
        await _service.ExecuteTask!.WaitAsync(WaitLimit);

        _status.Current.ShouldBe(SpeechModelInstallState.Ready);
        await _client.Received(SpeechModelIds.All.Count).InstallAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Test]
    public async Task A_pass_that_throws_counts_as_failed_is_logged_by_type_only_and_is_tried_again()
    {
        _client.ListInstalledAsync(default!, default).ThrowsAsyncForAnyArgs(new InvalidOperationException(SecretMarker));

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);

        _status.Current.ShouldBe(SpeechModelInstallState.FailedWillRetry);
        _logs.Messages.ShouldContain(message => message.Contains(nameof(InvalidOperationException)));
        string.Join(Environment.NewLine, _logs.AllText).ShouldNotContain(SecretMarker);
        _service.ExecuteTask!.IsCompleted.ShouldBeFalse();
    }

    [Test]
    public async Task Stopping_the_application_while_it_waits_ends_it_quietly()
    {
        ListAnswers((IReadOnlySet<string>?)null);

        var firstWait = _time.NextTimerCreated();
        await _service.StartAsync(CancellationToken.None);
        await firstWait.WaitAsync(WaitLimit);
        await _service.StopAsync(CancellationToken.None);

        _service.ExecuteTask!.IsCompletedSuccessfully.ShouldBeTrue();
        _logs.ErrorCount.ShouldBe(0);
    }

    [TestCase(1, SpeechModelInstallRules.FirstRetrySeconds)]
    [TestCase(2, SpeechModelInstallRules.FirstRetrySeconds * 2)]
    [TestCase(3, SpeechModelInstallRules.FirstRetrySeconds * 4)]
    [TestCase(100, SpeechModelInstallRules.MaxRetrySeconds)]
    public void The_wait_after_failures_grows_up_to_its_limit(int failures, int expectedSeconds) =>
        SpeechModelInstallRules.RetryDelay(failures).ShouldBe(TimeSpan.FromSeconds(expectedSeconds));

    private void ListAnswers(params IReadOnlySet<string>?[] answers)
    {
        var queue = new Queue<IReadOnlySet<string>?>(answers);
        _client.ListInstalledAsync(default!, default).ReturnsForAnyArgs(_ =>
        {
            Interlocked.Increment(ref _listCalls);
            return queue.Count > 1 ? queue.Dequeue() : queue.Peek();
        });
    }
}
