// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.LinkedDevices;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// WhatsApp: after the purge removed a linked-device note and its reference, the same message delivered again by the helper is older
/// than the retention floor, so the intake passes it over (TooOld) and no reference and no note come back.
/// </summary>
[TestFixture]
public class NotePurgeLinkedDeviceReplayTests
{
    private const int DaysAfterTheFloor = 1;

    private IntakeHarness _harness = null!;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _harness = new IntakeHarness();
    }

    [Test]
    public async Task A_message_redelivered_after_the_purge_is_not_noted_again()
    {
        var account = await IntakeHarness.SeedAsync();
        var line = LinkedDeviceTestData.Direct(1);
        (await HandleAsync(account, line)).ShouldBe(LinkedDeviceIntakeOutcome.Stored);
        (await IntakeHarness.CountAsync()).ShouldBe((1, 1));

        _harness.DistillClock.UtcNow = IntakeHarness.Now.AddDays(PipelineDefaults.NoteRetentionDays + DaysAfterTheFloor);
        await PurgeAsync();
        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));

        (await HandleAsync(account, line)).ShouldBe(LinkedDeviceIntakeOutcome.TooOld);

        (await IntakeHarness.CountAsync()).ShouldBe((0, 0));
    }

    private async Task<LinkedDeviceIntakeOutcome> HandleAsync(Guid account, LinkedDeviceMessage line)
    {
        var (intake, context) = _harness.Create();
        await using var _ = context;
        return await intake.HandleAsync(account, HelperNetwork.WhatsApp, line, CancellationToken.None);
    }

    private async Task PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        await new NotePurgeService(
            new MessagePurgeRepository(context), _harness.DistillClock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
    }
}
