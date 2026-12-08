// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The fail-closed audit on the real application and the guarded test database (<c>distill_test</c>): a confirmed action stores its
/// change and its audit row together; when the audit row cannot be stored, the change is rolled back and the outcome is Failed; an
/// undo whose audit fails after it wrote rolls back the inverse change, the mark and its row; a fetch that finds a pass running keeps
/// no Executed row, only its AlreadyRunning row; a second undo of the same entry is refused and changes nothing. The undo tests run as
/// an unrestricted session: outside a request the executor counts as restricted and would refuse the raise an undo of a lowering is. The
/// undo of marking a read note done only clears "done" and pins nothing, so the note stands under Done with "Read" again.
/// </summary>
[TestFixture]
public class AssistantActionAuditTransactionTests
{
    private const int NewBudget = 5000;

    [SetUp]
    public Task SetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task A_confirmed_action_stores_its_change_and_its_audit_row()
    {
        using var factory = new DistillApiFactory();

        var confirmed = await ConfirmAsync(factory);

        confirmed.Result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        await using var context = TestDatabase.CreateContext();
        (await BudgetAsync(context)).ShouldBe(NewBudget);
        var row = await context.AssistantActionLog.AsNoTracking().SingleAsync();
        row.Id.ShouldBe(confirmed.Result.LogId!.Value);
        row.Kind.ShouldBe(AssistantActionKind.DailyTokenLimit);
        row.Origin.ShouldBe(AssistantActionOrigin.ConfirmIcon);
        row.AfterValue.ShouldBe(NewBudget.ToString(CultureInfo.InvariantCulture));
    }

    [Test]
    public async Task A_change_whose_audit_row_cannot_be_stored_is_rolled_back()
    {
        var audit = new FakeAssistantActionLog { FailAddWith = new InvalidOperationException("audit refused") };
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IAssistantActionLogRepository>();
            services.AddSingleton<IAssistantActionLogRepository>(audit);
        });

        var confirmed = await ConfirmAsync(factory);

        confirmed.Result.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        confirmed.Result.LogId.ShouldBeNull();
        await using var context = TestDatabase.CreateContext();
        (await BudgetAsync(context)).ShouldNotBe(NewBudget);
        (await context.AssistantActionLog.AsNoTracking().CountAsync()).ShouldBe(0);
    }

    [Test]
    public async Task An_undo_whose_audit_fails_after_it_wrote_rolls_back_the_inverse_change_the_mark_and_its_row()
    {
        using var factory = new DistillApiFactory(services =>
        {
            AsUnrestrictedSession(services);
            services.RemoveAll<IAssistantActionLogRepository>();
            services.AddScoped<IAssistantActionLogRepository>(provider => new FailingUndoAuditLog(
                new AssistantActionLogRepository(provider.GetRequiredService<DistillDbContext>(), TimeProvider.System)));
        });
        var confirmed = await ConfirmAsync(factory);

        var undone = await UndoAsync(factory, confirmed.Result.LogId!.Value);

        undone.Result.Outcome.ShouldBe(AssistantActionOutcome.Failed);
        await using var context = TestDatabase.CreateContext();
        (await BudgetAsync(context)).ShouldBe(NewBudget);
        var row = await context.AssistantActionLog.AsNoTracking().SingleAsync();
        row.Id.ShouldBe(confirmed.Result.LogId!.Value);
        row.UndoneBy.ShouldBeNull();
    }

    [Test]
    public async Task A_fetch_that_finds_a_pass_running_keeps_only_its_already_running_row()
    {
        using var factory = new DistillApiFactory(services =>
        {
            services.RemoveAll<IPipelineBackgroundStarter>();
            services.AddSingleton<IPipelineBackgroundStarter, BusyPipelineStarter>();
        });
        var action = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.FetchNow, [], null, null, DateTime.UtcNow.AddMinutes(5));

        using var scope = factory.Services.CreateScope();
        var run = await scope.ServiceProvider.GetRequiredService<IAssistantActionService>().RunDirectAsync(action, [], CancellationToken.None);

        run.Result.Outcome.ShouldBe(AssistantActionOutcome.AlreadyRunning);
        await using var context = TestDatabase.CreateContext();
        var row = await context.AssistantActionLog.AsNoTracking().SingleAsync();
        row.Outcome.ShouldBe(AssistantActionOutcome.AlreadyRunning);
        row.Kind.ShouldBe(AssistantActionKind.FetchNow);
    }

    [Test]
    public async Task A_second_undo_of_the_same_entry_is_refused_and_changes_nothing()
    {
        using var factory = new DistillApiFactory(AsUnrestrictedSession);
        var confirmed = await ConfirmAsync(factory);
        var first = await UndoAsync(factory, confirmed.Result.LogId!.Value);
        await using (var context = TestDatabase.CreateContext())
        {
            (await BudgetAsync(context)).ShouldNotBe(NewBudget);
        }

        var second = await UndoAsync(factory, confirmed.Result.LogId!.Value);

        first.Result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        second.Result.Outcome.ShouldBe(AssistantActionOutcome.Refused);
        await using var check = TestDatabase.CreateContext();
        (await BudgetAsync(check)).ShouldNotBe(NewBudget);
        var rows = await check.AssistantActionLog.AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(2);
        rows.Single(entry => entry.Id == confirmed.Result.LogId).UndoneBy.ShouldBe(first.Result.LogId);
    }

    [Test]
    public async Task The_undo_of_marking_a_read_note_done_brings_it_back_under_done_with_its_mark_and_without_a_pin()
    {
        using var factory = new DistillApiFactory(AsUnrestrictedSession);
        var id = await NoteStateSeed.NoteAsync(await NoteStateSeed.AccountAsync(), facts: note =>
        {
            note.SourceReadState = SourceReadState.Read;
            note.SourceReadUtc = DateTime.UtcNow;
        });
        var action = new PendingAssistantAction(
            Guid.NewGuid(), AssistantActionKind.NotesDone, [id], AssistantActionDefaults.True, null, DateTime.UtcNow.AddMinutes(5));
        factory.Services.GetRequiredService<IPendingAssistantActionStore>().Open(action);
        AssistantActionExecution done;
        using (var scope = factory.Services.CreateScope())
        {
            done = (await scope.ServiceProvider.GetRequiredService<IAssistantActionService>()
                .ConfirmAsync(action.Id, AssistantActionOrigin.ConfirmIcon, CancellationToken.None)).ShouldNotBeNull();
        }

        done.Result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        var undone = await UndoAsync(factory, done.Result.LogId!.Value);

        undone.Result.Outcome.ShouldBe(AssistantActionOutcome.Executed);
        await using var context = TestDatabase.CreateContext();
        var note = await context.MessageNotes.AsNoTracking().SingleAsync(entry => entry.MessageRefId == id);
        (note.DoneUtc, note.KeptOpenUtc, note.SourceReadState).ShouldBe((null, null, SourceReadState.Read));
    }

    private static async Task<AssistantActionExecution> UndoAsync(DistillApiFactory factory, Guid logId)
    {
        using var scope = factory.Services.CreateScope();
        var actions = scope.ServiceProvider.GetRequiredService<IAssistantActionService>();
        return (await actions.UndoAsync(logId, CancellationToken.None)).ShouldNotBeNull();
    }

    private static async Task<AssistantActionExecution> ConfirmAsync(DistillApiFactory factory)
    {
        var store = factory.Services.GetRequiredService<IPendingAssistantActionStore>();
        var action = new PendingAssistantAction(
            Guid.NewGuid(),
            AssistantActionKind.DailyTokenLimit,
            [],
            NewBudget.ToString(CultureInfo.InvariantCulture),
            null,
            DateTime.UtcNow.AddMinutes(5));
        store.Open(action);

        using var scope = factory.Services.CreateScope();
        var actions = scope.ServiceProvider.GetRequiredService<IAssistantActionService>();
        return (await actions.ConfirmAsync(action.Id, AssistantActionOrigin.ConfirmIcon, CancellationToken.None)).ShouldNotBeNull();
    }

    private static void AsUnrestrictedSession(IServiceCollection services)
    {
        services.RemoveAll<IOwnerSessionState>();
        services.AddSingleton(Substitute.For<IOwnerSessionState>());
    }

    private static Task<int?> BudgetAsync(DistillDbContext context) =>
        context.DistillSettings.AsNoTracking().Select(setting => setting.DailyTokenBudget).SingleOrDefaultAsync();
}
