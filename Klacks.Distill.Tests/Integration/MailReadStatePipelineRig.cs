// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// One password mailbox and a real pipeline over the test database, with the fake reader, the fake distiller and a clock the test
/// moves between passes. Every pass runs in its own database context, as in the application. With the read-state repository (the
/// default) the pass asks for and stores read states; without it the pipeline is the one of the other tests.
/// </summary>
internal sealed class MailReadStatePipelineRig
{
    internal static readonly DateTime Start = new(2026, 12, 7, 8, 0, 0, DateTimeKind.Utc);
    internal static readonly Guid AccountId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    private const string MailboxPassword = "mailbox-secret-1jb-7c2d";
    private const string TestClientId = "11111111-2222-3333-4444-555555555555";
    private const int Budget = 1000;

    private readonly DataProtectionSecretProtector _protector = new(new EphemeralDataProtectionProvider());

    internal FakeSourceReader Reader { get; } = new();

    internal FakeDistiller Distiller { get; } = new();

    internal MovableClock Clock { get; } = new(Start);

    internal async Task AddAccountAsync(bool stepBackWhenRead = true, bool stepBackWhenAnswered = true)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = AccountId, DisplayName = "Mail", Host = "imap.read-state.example", Port = 993, UseSsl = true, UserName = "user",
            ProtectedSecret = _protector.Protect(MailboxPassword), Folder = "INBOX", IsEnabled = true, CreatedUtc = Start,
            StepBackWhenRead = stepBackWhenRead, StepBackWhenAnswered = stepBackWhenAnswered,
        });
        await context.SaveChangesAsync();
    }

    internal async Task<PipelineRunResult> RunAsync(bool withReadStates = true)
    {
        await using var context = TestDatabase.CreateContext();
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context),
            new MessageRepository(context),
            new LlmUsageRepository(context),
            Reader,
            new FakeChatSourceReader(),
            new ChatCursorRepository(context),
            Distiller,
            new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(context),
                _protector,
                Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = TestClientId }),
                NullLogger<MailboxCredentialResolver>.Instance),
            Clock,
            new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(
                new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, Budget, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance,
            readStates: withReadStates ? new MailReadStateRepository(context) : null);
        return await pipeline.RunOnceAsync(CancellationToken.None);
    }

    internal static SourceMessage Mail(long uid, SourceReadState readStateAtCapture = SourceReadState.Unknown) => new(
        uid, ExternalMessageId.Build(FakeSourceReader.UidValidity, uid), "Anna", "anna@example.org", $"Subject {uid}", Start, "Body",
        false, MessagePlatform.Mail, ReadStateAtCapture: readStateAtCapture, InternetMessageId: MessageIdOf(uid));

    internal static string MessageIdOf(long uid) => $"<mail-{uid}@example.org>";

    internal static string IdOf(long uid) => ExternalMessageId.Build(FakeSourceReader.UidValidity, uid);
}
