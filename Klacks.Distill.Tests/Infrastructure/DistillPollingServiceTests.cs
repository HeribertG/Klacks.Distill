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
        _pipeline.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(new PipelineRunResult(0, 0, 0, 0, 0, 0, 0, 0));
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

    private DistillPollingService NewService() => new(
        _provider.GetRequiredService<IServiceScopeFactory>(),
        Options.Create(new DistillOptions()),
        _gate,
        new CapturingLogger<DistillPollingService>(_logs));
}
