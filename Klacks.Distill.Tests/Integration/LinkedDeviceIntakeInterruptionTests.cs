// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.LinkedDevices;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The intake rows of the interruption table: a failed commit, a lost commit answer, a redelivery after the ack never left, the
/// intake deadline, a late commit, racing lines, a delete on either side of a line, and a lock held too long. Every outcome is
/// counted in the database as well as in the returned outcomes.
/// </summary>
[TestFixture]
public class LinkedDeviceIntakeInterruptionTests
{
    private IntakeHarness _harness = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _harness = new IntakeHarness();
    }

    [Test]
    public async Task A_failed_commit_leaves_neither_reference_nor_note_and_is_nacked()
    {
        var account = await IntakeHarness.SeedAsync();
        var hook = new CommitHookInterceptor { BeforeCommit = _ => throw new InvalidOperationException("commit refused in test") };
        var (intake, context) = _harness.Create(hook);
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.StorageFailed);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_commit_whose_answer_was_lost_is_acked_after_the_note_is_found()
    {
        var account = await IntakeHarness.SeedAsync();
        var hook = new CommitHookInterceptor { AfterCommit = _ => throw new IOException("answer lost in test") };
        var (intake, context) = _harness.Create(hook);
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Stored);

        hook.Commits.ShouldBe(1);
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_stored_line_whose_ack_never_left_is_acked_as_a_duplicate_on_redelivery()
    {
        var account = await IntakeHarness.SeedAsync();
        var line = LinkedDeviceTestData.Direct(1);
        var (first, firstContext) = _harness.Create();
        await using (firstContext)
        {
            (await first.HandleAsync(account, HelperNetwork.WhatsApp, line, CancellationToken.None)).ShouldBe(LinkedDeviceIntakeOutcome.Stored);
        }

        var (second, secondContext) = _harness.Create();
        await using var _ = secondContext;
        (await second.HandleAsync(account, HelperNetwork.WhatsApp, line with { Seq = 1 }, CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Duplicate);

        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task An_intake_that_runs_past_its_deadline_is_nacked_and_stores_nothing()
    {
        var account = await IntakeHarness.SeedAsync();
        var hook = new CommitHookInterceptor
        {
            BeforeCommit = token =>
            {
                _harness.Clock.Advance(TimeSpan.FromSeconds(21));
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
        };
        var (intake, context) = _harness.Create(hook);
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.StorageFailed);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_commit_that_finishes_after_the_deadline_is_still_acked()
    {
        var account = await IntakeHarness.SeedAsync();
        var hook = new CommitHookInterceptor
        {
            AfterCommit = token =>
            {
                _harness.Clock.Advance(TimeSpan.FromSeconds(21));
                token.ThrowIfCancellationRequested();
                return Task.CompletedTask;
            },
        };
        var (intake, context) = _harness.Create(hook);
        await using var _ = context;

        (await intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None))
            .ShouldBe(LinkedDeviceIntakeOutcome.Stored);

        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task Two_racing_lines_with_one_external_id_store_one_reference_and_one_note_and_both_are_acked()
    {
        var account = await IntakeHarness.SeedAsync();
        var line = LinkedDeviceTestData.Direct(1);
        var (first, firstContext) = _harness.Create();
        var (second, secondContext) = _harness.Create();
        await using var a = firstContext;
        await using var b = secondContext;

        var outcomes = await Task.WhenAll(
            first.HandleAsync(account, HelperNetwork.WhatsApp, line, CancellationToken.None),
            second.HandleAsync(account, HelperNetwork.WhatsApp, line with { Seq = 2 }, CancellationToken.None));

        outcomes.ShouldBe([LinkedDeviceIntakeOutcome.Stored, LinkedDeviceIntakeOutcome.Duplicate], ignoreOrder: true);
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task Racing_writers_without_the_lock_still_store_one_reference_through_the_unique_index()
    {
        var account = await IntakeHarness.SeedAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ =>
        {
            await using var context = TestDatabase.CreateContext();
            var reference = new MessageRef
            {
                Id = Guid.NewGuid(), SourceAccountId = account, ExternalId = $"{LinkedDeviceTestData.AnnaKey}:RACE1",
                Platform = MessagePlatform.WhatsApp, ReceivedUtc = IntakeHarness.Now, State = ProcessingState.Distilled,
                CreatedUtc = IntakeHarness.Now, ChatContext = ChatContext.DirectMessage, ExcludedFromAi = true,
            };
            var note = new MessageNote
            {
                Id = Guid.NewGuid(), Topic = "T", Gist = "G", Importance = 4, Reason = "R", Language = "und", CreatedUtc = IntakeHarness.Now,
                ExpiresUtc = IntakeHarness.Now, WithoutAi = true, GistKind = NoteGistKind.Template,
            };
            return await new MessageRepository(context).AddNotifiedRefAsync(reference, note, CancellationToken.None);
        }));

        results.Count(result => result == NotifiedRefWrite.Added).ShouldBe(1);
        results.Count(result => result == NotifiedRefWrite.Duplicate).ShouldBe(7);
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
    }

    [Test]
    public async Task A_line_whose_account_is_deleted_meanwhile_is_nacked_account_gone()
    {
        var account = await IntakeHarness.SeedAsync();
        var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        var line = intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None);
        await using (var deleting = TestDatabase.CreateContext())
        {
            await new SourceAccountRepository(deleting).RemoveAsync(account, CancellationToken.None);
        }

        held.Dispose();
        (await line.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(LinkedDeviceIntakeOutcome.AccountGone);
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task A_delete_waits_for_the_line_in_flight_and_then_removes_its_rows()
    {
        var account = await IntakeHarness.SeedAsync();
        var inCommit = new TaskCompletionSource();
        var release = new TaskCompletionSource();
        var hook = new CommitHookInterceptor
        {
            BeforeCommit = async _ =>
            {
                inCommit.TrySetResult();
                await release.Task;
            },
        };
        var (intake, context) = _harness.Create(hook);
        await using var _ = context;
        var line = intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None);
        await inCommit.Task.WaitAsync(TimeSpan.FromSeconds(10));

        var deleteLock = _harness.Lock.AcquireAsync(account, CancellationToken.None);
        await Task.Delay(50);
        deleteLock.IsCompleted.ShouldBeFalse();
        release.SetResult();
        (await line.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(LinkedDeviceIntakeOutcome.Stored);
        using (await deleteLock.WaitAsync(TimeSpan.FromSeconds(10)))
        {
            (await IntakeHarness.CountAsync()).ShouldBe((1, 1));
            await using var deleting = TestDatabase.CreateContext();
            await new SourceAccountRepository(deleting).RemoveAsync(account, CancellationToken.None);
        }

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    [Test]
    public async Task An_intake_that_cannot_get_the_account_lock_in_time_is_nacked_account_gone()
    {
        var account = await IntakeHarness.SeedAsync();
        using var held = await _harness.Lock.AcquireAsync(account, CancellationToken.None);
        var (intake, context) = _harness.Create();
        await using var _ = context;

        var line = intake.HandleAsync(account, HelperNetwork.WhatsApp, LinkedDeviceTestData.Direct(1), CancellationToken.None);
        var elapsed = await FakeTimeSteps.AdvanceUntilDoneAsync(_harness.Clock, line, TimeSpan.FromSeconds(1), 40);

        (await line).ShouldBe(LinkedDeviceIntakeOutcome.AccountGone);
        elapsed.ShouldBe(TimeSpan.FromSeconds(15));
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }
}
