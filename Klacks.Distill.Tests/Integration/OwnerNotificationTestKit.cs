// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// What the wire, log-leak and pipeline-independence tests of the owner notifications share: the service overrides that put a
/// movable clock and a stand-in for the bot service into the real application (polling effectively on, so a failing mail account
/// counts; Trace logging for every category when asked), the rows that make the channel ready and the four situations real, and one
/// tick exactly like the background service runs it (detect, reconcile, dispatch, each in its own scope).
/// </summary>
internal static class OwnerNotificationTestKit
{
    internal const string Token = "123456789:AAEhBP0av28H-tokmarker9f31x0123456789";
    internal const string TokenMarker = "tokmarker9f31x";
    internal const string BotName = "distill_owner_bot";
    internal const string SendAnswer = """{"ok":true,"result":{"message_id":7}}""";
    internal const long ChatId = 8473920165;
    internal const int TestBudget = 1000;
    internal const string LinkBase = "http://127.0.0.1:5080";

    private static readonly string[] OutputProviders = ["Console", "Debug", "EventLog", "EventSource"];

    private const string CarrierName = "carrier";
    private const string CarrierHost = "carrier.example";
    private const int ImapPort = 993;
    private const int NoteLifetimeDays = 90;
    private const int NoteImportance = 3;
    private const string NoteLanguage = "en";
    private const string NoteReason = "reason";

    internal static Action<IServiceCollection> Overrides(MovableClock clock, HttpMessageHandler bot, bool traceLogs = false) => services =>
    {
        services.RemoveAll<IDistillClock>();
        services.AddSingleton<IDistillClock>(clock);
        services.AddHttpClient(TelegramBotApiContract.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => bot);
        services.PostConfigure<DeploymentOptions>(options => options.ListeningUrls = LinkBase);
        services.Configure<DistillOptions>(options =>
        {
            options.PollingEnabled = true;
            options.DailyTokenBudget = TestBudget;
        });
        if (traceLogs)
        {
            services.PostConfigure<LoggerFilterOptions>(options =>
            {
                options.Rules.Clear();
                options.MinLevel = LogLevel.Trace;
                foreach (var provider in OutputProviders)
                {
                    options.Rules.Add(new LoggerFilterRule(provider, null, LogLevel.None, null));
                }
            });
        }
    };

    internal static async Task SeedReadyChannelAsync(
        IServiceProvider services, DateTime pairedUtc, string language = "en", string token = Token, long chatId = ChatId)
    {
        using var scope = services.CreateScope();
        var settings = scope.ServiceProvider.GetRequiredService<IOwnerNotificationSettingsRepository>();
        var protector = scope.ServiceProvider.GetRequiredService<ISecretProtector>();
        await settings.SaveOwnerChoicesAsync(true, language, CancellationToken.None);
        await settings.SaveBotAsync(protector.Protect(token), BotName, CancellationToken.None);
        await settings.SavePairedChatAsync(chatId, pairedUtc, CancellationToken.None);
    }

    internal static async Task<Guid> SeedAccountAsync(
        DateTime now, string displayName, string userName, string host, bool needsSignIn = false, string? lastError = null, DateTime? lastSyncUtc = null)
    {
        var account = new SourceAccount
        {
            Id = Guid.NewGuid(), Kind = SourceKind.Imap, AuthKind = SourceAuthKind.Password, DisplayName = displayName, Host = host,
            Port = ImapPort, UseSsl = true, UserName = userName, ProtectedSecret = "x", Folder = "INBOX", IsEnabled = true, CreatedUtc = now,
            NeedsSignIn = needsSignIn, LastError = lastError, LastSyncUtc = lastSyncUtc,
        };
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(account);
        await context.SaveChangesAsync();
        return account.Id;
    }

    internal static async Task SetLastSyncAsync(Guid accountId, DateTime lastSyncUtc)
    {
        await using var context = TestDatabase.CreateContext();
        var account = await context.SourceAccounts.FindAsync(accountId);
        account!.LastSyncUtc = lastSyncUtc;
        await context.SaveChangesAsync();
    }

    internal static async Task<Guid> SeedNoteAsync(
        DateTime now, DateOnly? deadline, string topic, string gist, string senderName, string senderAddress, string subject)
    {
        var carrier = await SeedAccountAsync(now, CarrierName, CarrierName, CarrierHost);
        var reference = new MessageRef
        {
            Id = Guid.NewGuid(), SourceAccountId = carrier, ExternalId = Guid.NewGuid().ToString("N"), Platform = MessagePlatform.Mail,
            SenderName = senderName, SenderAddress = senderAddress, Subject = subject, ReceivedUtc = now, State = ProcessingState.Distilled,
            CreatedUtc = now,
        };
        var note = new MessageNote
        {
            Id = Guid.NewGuid(), MessageRefId = reference.Id, Topic = topic, Gist = gist, ExpectedAction = gist, Importance = NoteImportance,
            Kind = NoteKind.Notification, Reason = NoteReason, Language = NoteLanguage, CreatedUtc = now,
            ExpiresUtc = now.AddDays(NoteLifetimeDays), Deadline = deadline,
        };
        await using var context = TestDatabase.CreateContext();
        context.MessageRefs.Add(reference);
        context.MessageNotes.Add(note);
        await context.SaveChangesAsync();
        return note.Id;
    }

    internal static async Task SeedUsedUpBudgetAsync(DateOnly day)
    {
        await using var context = TestDatabase.CreateContext();
        context.LlmUsageDays.Add(new LlmUsageDay { Day = day, InputTokens = TestBudget, OutputTokens = 0 });
        await context.SaveChangesAsync();
    }

    internal static async Task TickAsync(IServiceProvider services, MovableClock clock, DateTime at)
    {
        clock.UtcNow = at;
        using (var scope = services.CreateScope())
        {
            var conditions = await scope.ServiceProvider.GetRequiredService<OwnerNotificationDetector>().DetectAsync(CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<OwnerNotificationLedger>().ReconcileAsync(conditions, at, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<SecurityAlertDetector>().DetectAsync(CancellationToken.None);
        }

        await DispatchAsync(services, clock, at);
    }

    internal static async Task DispatchAsync(IServiceProvider services, MovableClock clock, DateTime at)
    {
        clock.UtcNow = at;
        using var scope = services.CreateScope();
        var dispatcher = scope.ServiceProvider.GetRequiredService<OwnerNotificationDispatcher>();
        await dispatcher.DispatchSecurityAsync(CancellationToken.None);
        await dispatcher.DispatchAsync(CancellationToken.None);
    }
}
