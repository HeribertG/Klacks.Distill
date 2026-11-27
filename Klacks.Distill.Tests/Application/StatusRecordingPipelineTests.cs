// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Background;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Integration;
using Shouldly;

namespace Klacks.Distill.Tests.Application;

[TestFixture]
public class StatusRecordingPipelineTests
{
    private const int Fetched = 7;

    private static readonly DateTime Now = new(2026, 11, 26, 8, 0, 0, DateTimeKind.Utc);

    private InMemoryPipelineStatusStore _store = null!;

    [SetUp]
    public void SetUp() => _store = new InMemoryPipelineStatusStore();

    [Test]
    public async Task A_completed_pass_is_recorded_with_its_counters_and_nothing_runs_afterwards()
    {
        var result = new PipelineRunResult(Fetched, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

        await New(new StubDistillPipeline { Result = result }).RunOnceAsync(CancellationToken.None);

        var snapshot = _store.Snapshot();
        snapshot.RunningSinceUtc.ShouldBeNull();
        snapshot.LastPass.ShouldBe(new PipelineLastPass(Now, Now, PipelinePassOutcome.Completed, result));
    }

    [Test]
    public async Task A_running_pass_is_visible_until_it_ends()
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stub = new StubDistillPipeline { Release = release };

        var pass = New(stub).RunOnceAsync(CancellationToken.None);
        await stub.Entered.Task;

        _store.Snapshot().RunningSinceUtc.ShouldBe(Now);
        release.SetResult();
        await pass;
        _store.Snapshot().RunningSinceUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_failed_pass_is_recorded_as_failed_and_the_exception_still_reaches_the_caller()
    {
        var stub = new StubDistillPipeline { Failure = new InvalidOperationException("boom") };

        await Should.ThrowAsync<InvalidOperationException>(() => New(stub).RunOnceAsync(CancellationToken.None));

        _store.Snapshot().LastPass!.Outcome.ShouldBe(PipelinePassOutcome.Failed);
        _store.Snapshot().LastPass!.Counters.ShouldBeNull();
        _store.Snapshot().RunningSinceUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_cancelled_pass_is_recorded_as_cancelled()
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        var stub = new StubDistillPipeline { Failure = new OperationCanceledException(cancellation.Token) };

        await Should.ThrowAsync<OperationCanceledException>(() => New(stub).RunOnceAsync(cancellation.Token));

        _store.Snapshot().LastPass!.Outcome.ShouldBe(PipelinePassOutcome.Cancelled);
        _store.Snapshot().RunningSinceUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_cancellation_that_did_not_come_from_the_caller_is_recorded_as_failed()
    {
        var stub = new StubDistillPipeline { Failure = new TaskCanceledException() };

        await Should.ThrowAsync<TaskCanceledException>(() => New(stub).RunOnceAsync(CancellationToken.None));

        _store.Snapshot().LastPass!.Outcome.ShouldBe(PipelinePassOutcome.Failed);
    }

    private StatusRecordingPipeline New(StubDistillPipeline inner) => new(inner, _store, new FixedClock(Now));
}
