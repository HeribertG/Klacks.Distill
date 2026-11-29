// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The purge decorator: it runs after the pass (the pass sees every note still there), adds its counters to the result, returns the
/// pass result unchanged when the purge fails (logged by exception type only) or is cancelled, does nothing while the switch is off,
/// still runs after a failing pass (whose exception reaches the caller unchanged, also when the purge fails too) and is not run after a
/// cancelled pass.
/// </summary>
[TestFixture]
public class PurgingPipelineTests
{
    private const string FailureMarker = "failure-marker-5b2e";

    private static readonly Guid MailAccount = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly DateTime Later = PurgeSeed.Written.AddDays(91);
    private static readonly PipelineRunResult PassResult = new(3, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private int _notesDuringPass;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        await PurgeSeed.AddMailAccountAsync(MailAccount, 7, 1000);
        _notesDuringPass = -1;
    }

    [Test]
    public async Task The_purge_runs_after_the_pass_and_its_counters_join_the_result()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, "7:10", PurgeSeed.Written);
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(_ => PassSeesTheNoteAsync());
        await using var context = TestDatabase.CreateContext();

        var result = await Pipeline(inner, new MessagePurgeRepository(context), enabled: true).RunOnceAsync(CancellationToken.None);

        _notesDuringPass.ShouldBe(1);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        result.Fetched.ShouldBe(3);
        result.Distilled.ShouldBe(2);
        result.NotesPurged.ShouldBe(1);
        result.ReferencesRemoved.ShouldBe(1);
        result.ReferencesBared.ShouldBe(0);
    }

    [Test]
    public async Task A_failing_purge_never_changes_the_pass_result_and_is_logged_by_exception_type_only()
    {
        var repository = Substitute.For<IMessagePurgeRepository>();
        repository.ListWithExpiredNoteAsync(default, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException(FailureMarker));
        var logs = new LogCapture();

        var result = await Pipeline(Inner(), repository, enabled: true, new CapturingLogger<PurgingPipeline>(logs))
            .RunOnceAsync(CancellationToken.None);

        result.ShouldBe(PassResult);
        logs.Messages.Single().ShouldContain(nameof(InvalidOperationException));
        logs.Messages.Single().ShouldNotContain(FailureMarker);
        logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_during_the_purge_after_a_completed_pass_keeps_the_pass_result_with_the_purge_counters_zero()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var repository = Substitute.For<IMessagePurgeRepository>();
        repository.ListWithExpiredNoteAsync(default, default, default).ThrowsAsyncForAnyArgs(new OperationCanceledException(cancelled.Token));
        var logs = new LogCapture();

        var result = await Pipeline(Inner(), repository, enabled: true, new CapturingLogger<PurgingPipeline>(logs))
            .RunOnceAsync(cancelled.Token);

        result.ShouldBe(PassResult);
        await repository.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default!, default!, default);
        logs.Messages.ShouldBeEmpty();
    }

    [Test]
    public async Task With_the_switch_off_the_purge_is_not_asked_and_the_counters_stay_zero()
    {
        var repository = Substitute.For<IMessagePurgeRepository>();

        var result = await Pipeline(Inner(), repository, enabled: false).RunOnceAsync(CancellationToken.None);

        result.ShouldBe(PassResult);
        await repository.DidNotReceiveWithAnyArgs().ListWithExpiredNoteAsync(default, default, default);
        await repository.DidNotReceiveWithAnyArgs().ListWaitingOlderThanAsync(default, default, default, default);
        await repository.DidNotReceiveWithAnyArgs().ListBareMailAsync(default, default, default);
        await repository.DidNotReceiveWithAnyArgs().ApplyAsync(default!, default!, default!, default);
    }

    [Test]
    public async Task After_a_failing_pass_the_purge_still_runs_and_the_pass_exception_reaches_the_caller_unchanged()
    {
        await PurgeSeed.AddNoteAsync(MailAccount, "7:10", PurgeSeed.Written);
        var passFailure = new IOException(FailureMarker);
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).ThrowsAsyncForAnyArgs(passFailure);
        await using var context = TestDatabase.CreateContext();

        var thrown = await Should.ThrowAsync<IOException>(
            () => Pipeline(inner, new MessagePurgeRepository(context), enabled: true).RunOnceAsync(CancellationToken.None));

        thrown.ShouldBeSameAs(passFailure);
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task A_failing_purge_after_a_failing_pass_is_logged_by_exception_type_and_never_masks_the_pass_exception()
    {
        var passFailure = new IOException(FailureMarker);
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).ThrowsAsyncForAnyArgs(passFailure);
        var repository = Substitute.For<IMessagePurgeRepository>();
        repository.ListWithExpiredNoteAsync(default, default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException(FailureMarker));
        var logs = new LogCapture();

        var thrown = await Should.ThrowAsync<IOException>(
            () => Pipeline(inner, repository, enabled: true, new CapturingLogger<PurgingPipeline>(logs)).RunOnceAsync(CancellationToken.None));

        thrown.ShouldBeSameAs(passFailure);
        logs.Messages.Single().ShouldContain(nameof(InvalidOperationException));
        logs.Messages.Single().ShouldNotContain(FailureMarker);
        logs.Exceptions.ShouldBeEmpty();
    }

    [Test]
    public async Task A_cancellation_during_the_purge_after_a_failing_pass_never_masks_the_pass_exception()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var passFailure = new IOException(FailureMarker);
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).ThrowsAsyncForAnyArgs(passFailure);
        var repository = Substitute.For<IMessagePurgeRepository>();
        repository.ListWithExpiredNoteAsync(default, default, default).ThrowsAsyncForAnyArgs(new OperationCanceledException(cancelled.Token));

        var thrown = await Should.ThrowAsync<IOException>(() => Pipeline(inner, repository, enabled: true).RunOnceAsync(cancelled.Token));

        thrown.ShouldBeSameAs(passFailure);
    }

    [Test]
    public async Task A_cancelled_pass_reaches_the_caller_and_the_purge_is_not_run()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).ThrowsAsyncForAnyArgs(new OperationCanceledException(cancelled.Token));
        var repository = Substitute.For<IMessagePurgeRepository>();

        await Should.ThrowAsync<OperationCanceledException>(() => Pipeline(inner, repository, enabled: true).RunOnceAsync(cancelled.Token));

        await repository.DidNotReceiveWithAnyArgs().ListWithExpiredNoteAsync(default, default, default);
    }

    private async Task<PipelineRunResult> PassSeesTheNoteAsync()
    {
        _notesDuringPass = await PurgeSeed.NoteCountAsync();
        return PassResult;
    }

    private static IDistillPipeline Inner()
    {
        var inner = Substitute.For<IDistillPipeline>();
        inner.RunOnceAsync(Arg.Any<CancellationToken>()).Returns(PassResult);
        return inner;
    }

    private static PurgingPipeline Pipeline(
        IDistillPipeline inner, IMessagePurgeRepository repository, bool enabled, ILogger<PurgingPipeline>? logger = null) => new(
        inner,
        new NotePurgeService(
            repository, new FixedClock(Later), Options.Create(new DistillOptions { NotePurgeEnabled = enabled }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero),
        logger ?? NullLogger<PurgingPipeline>.Instance);
}
