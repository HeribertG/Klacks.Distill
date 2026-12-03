// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Assistant.Actions;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models.Assistant;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The fail-closed audit on the real application and the guarded test database (<c>distill_test</c>): a confirmed action stores its
/// change and its audit row together; when the audit row cannot be stored, the change is rolled back and the outcome is Failed.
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

    private static Task<int?> BudgetAsync(DistillDbContext context) =>
        context.DistillSettings.AsNoTracking().Select(setting => setting.DailyTokenBudget).SingleOrDefaultAsync();
}
