// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.LinkedDevices;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Tests.Infrastructure;
using Klacks.Distill.Tests.Integration;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Distill.Tests.LinkedDevices;

/// <summary>
/// Builds a <see cref="LinkedDeviceIntake"/> over the real repositories on the test database, one context per intake (like one DI
/// scope per line), with a shared account lock, a fake clock for the deadline and the lock wait, a movable "now" for new rows and the
/// retention floor, an optional commit hook, and model fakes that record every call (they must stay at zero). Seeds a WhatsApp or
/// Signal account.
/// </summary>
internal sealed class IntakeHarness
{
    internal static readonly DateTime Now = new(2026, 11, 28, 9, 0, 0, DateTimeKind.Utc);

    internal ManualTimeProvider Clock { get; } = new(new DateTimeOffset(Now));

    internal MovableClock DistillClock { get; } = new(Now);

    internal LinkedDeviceLock Lock { get; }

    internal FakeDistiller Distiller { get; } = new();

    internal FakeBulkChecker BulkChecker { get; } = new();

    internal LogCapture Logs { get; } = new();

    internal string NoteLanguage { get; set; } = "de";

    internal IntakeHarness() => Lock = new LinkedDeviceLock(Clock);

    internal static async Task<Guid> SeedAsync(
        SourceKind kind = SourceKind.WhatsApp, bool previewEnabled = true, bool includeBots = true, bool enabled = true)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = kind, AuthKind = SourceAuthKind.LinkedDevice, DisplayName = kind.ToString(), UserName = "Owner (…42)",
            ProtectedSecret = "p", IsEnabled = enabled, ProcessingMode = SourceProcessingMode.NotifyOnly, NotifyPreviewEnabled = previewEnabled,
            IncludeBotMessages = includeBots, ExternalUserId = LinkedDeviceTestData.SelfKey, CreatedUtc = Now.AddDays(-1),
        };
        await using var context = TestDatabase.CreateContext();
        await new SourceAccountRepository(context).AddLinkedDeviceAsync(account, CancellationToken.None);
        return account.Id;
    }

    internal (LinkedDeviceIntake Intake, DistillDbContext Context) Create(CommitHookInterceptor? hook = null)
    {
        var builder = TestDatabase.CreateOptionsBuilder();
        if (hook is not null)
        {
            builder.AddInterceptors(hook);
        }

        var context = new DistillDbContext(builder.Options);
        var intake = new LinkedDeviceIntake(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), Distiller, BulkChecker,
            DistillClock, new FixedDistillSettingsProvider(new EffectiveDistillSettings(NoteLanguage, 0, StartGreetingMode.Model)), new UsageRecordingBreaker(),
            Lock, Clock, new CapturingLogger<LinkedDeviceIntake>(Logs));
        return (intake, context);
    }

    internal static async Task<(int Refs, int Notes)> CountAsync()
    {
        await using var check = TestDatabase.CreateContext();
        return (await check.MessageRefs.CountAsync(), await check.MessageNotes.CountAsync());
    }
}
