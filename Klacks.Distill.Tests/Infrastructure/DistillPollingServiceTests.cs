// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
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
    private IDistillPipeline _pipeline = null!;
    private IPipelineRunGate _gate = null!;
    private ServiceProvider _provider = null!;
    private LogCapture _logs = null!;

    [SetUp]
    public void SetUp()
    {
        _pipeline = Substitute.For<IDistillPipeline>();
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0));
        _gate = Substitute.For<IPipelineRunGate>();
        _provider = new ServiceCollection().AddScoped(_ => _pipeline).BuildServiceProvider();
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

    [TestCase(0)]
    [TestCase(-5)]
    public async Task A_poll_interval_below_one_minute_is_treated_as_one_minute_and_does_not_stop_the_host(int minutes)
    {
        var ran = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _gate.TryEnter().Returns(Substitute.For<IDisposable>());
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            ran.TrySetResult();
            return new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
        });
        var service = new DistillPollingService(
            _provider.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(new DistillOptions { PollIntervalMinutes = minutes }),
            _gate,
            new CapturingLogger<DistillPollingService>(_logs));

        await service.StartAsync(CancellationToken.None);
        await ran.Task.WaitAsync(TimeSpan.FromSeconds(10));
        await service.StopAsync(CancellationToken.None);

        service.ExecuteTask!.IsFaulted.ShouldBeFalse();
    }

    private DistillPollingService NewService() => new(
        _provider.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new DistillOptions()),
        _gate,
        new CapturingLogger<DistillPollingService>(_logs));
}
