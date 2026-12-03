// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Domain.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Mastodon;
using Klacks.Distill.Api.Infrastructure.Network;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// One Mastodon account on the test database read by the real pipeline, chat pass and Mastodon reader against the in-memory instance
/// (<see cref="FakeMastodonServer"/>): a movable clock, a fake distiller, the captured log of every component, and helpers to seed the
/// account and to build notifications. Every run uses a context of its own. The account is connected two days before the start time, so
/// notifications from the hours before the start are not backlog.
/// </summary>
internal sealed class MastodonPipelineRig : IDisposable
{
    internal const string OwnId = "109";
    internal const string Token = "mastodon-token-marker-0123456789abcdef";
    internal const string DefaultHost = "social.example";
    internal const int IdBase = 10000;
    internal const int StatusBase = 50000;
    internal const int ConnectedDaysBefore = 2;
    internal const int Budget = 100000;

    internal static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    internal static readonly Guid AccountId = Guid.Parse("66666666-6666-6666-6666-666666666666");

    private readonly string _host;

    internal MastodonPipelineRig(string host = DefaultHost)
    {
        _host = host;
        Clock = new MovableClock(Start);
        Time = new ManualTimeProvider(new DateTimeOffset(Start));
        Protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        Server = new FakeMastodonServer();
        Distiller = new FakeDistiller();
        Logs = new LogCapture();
    }

    internal FakeMastodonServer Server { get; }

    internal FakeDistiller Distiller { get; }

    internal LogCapture Logs { get; }

    internal FakeLlmProviderFactory Llm { get; } = new();

    internal int TokenBudget { get; set; } = Budget;

    internal MovableClock Clock { get; }

    internal ManualTimeProvider Time { get; }

    internal DataProtectionSecretProtector Protector { get; }

    internal string Host => _host;

    internal static string Id(int number) => (IdBase + number).ToString(CultureInfo.InvariantCulture);

    internal static string StatusId(int number) => (StatusBase + number).ToString(CultureInfo.InvariantCulture);

    internal static string ExternalId(int number) => MastodonId.BuildExternalId(Id(number), StatusId(number));

    internal static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    internal static JsonObject Note(
        int number, string type = "mention", DateTime? created = null, string visibility = "public", string? replyTo = null,
        string content = "<p>Hello</p>", string spoiler = "", bool bot = false) =>
        MastodonTestJson.NotificationNode(
            Id(number), type, StatusId(number), content: content, visibility: visibility, inReplyToAccountId: replyTo, spoilerText: spoiler,
            bot: bot, created: Iso(created ?? Start.AddHours(-1).AddSeconds(number)));

    internal void AddMentions(int from, int to)
    {
        for (var number = from; number <= to; number++)
        {
            Server.Add(Note(number));
        }
    }

    internal async Task SeedAccountAsync(
        SourceProcessingMode mode = SourceProcessingMode.NotifyOnly, bool previewEnabled = true, DateTime? connectedUtc = null)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = AccountId, Kind = SourceKind.Mastodon, AuthKind = SourceAuthKind.MastodonToken, DisplayName = "Mastodon", Host = _host,
            Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = "owner@" + _host, ProtectedSecret = Protector.Protect(Token),
            IsEnabled = true, CreatedUtc = connectedUtc ?? Start.AddDays(-ConnectedDaysBefore), ExternalUserId = OwnId,
            ProcessingMode = mode, NotifyPreviewEnabled = previewEnabled,
        });
        await context.SaveChangesAsync();
    }

    internal async Task<PipelineRunResult> RunAsync(Func<IMessageRepository, IMessageRepository>? wrap = null)
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context, wrap).RunOnceAsync(CancellationToken.None);
    }

    internal DistillPipeline CreatePipeline(DistillDbContext context, Func<IMessageRepository, IMessageRepository>? wrap = null)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ =>
        {
            var http = new HttpClient(Server.Handler, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MastodonApiConstants.ClientOptions);
            return http;
        });
        var client = new MastodonApiClient(factory, MastodonApiConstants.ClientOptions, new CapturingLogger<MastodonApiClient>(Logs));
        var reader = new MastodonChatReader(client, Clock, new CapturingLogger<MastodonChatReader>(Logs));
        var accounts = new SourceAccountRepository(context);
        IMessageRepository messages = new MessageRepository(context);
        if (wrap is not null)
        {
            messages = wrap(messages);
        }

        return new DistillPipeline(
            accounts, messages, new LlmUsageRepository(context), new FakeSourceReader(), reader, new ChatCursorRepository(context), Distiller,
            new FakeBulkChecker(),
            new MailboxCredentialResolver(
                accounts, Protector, Substitute.For<IMicrosoftTokenClient>(), new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }), new CapturingLogger<MailboxCredentialResolver>(Logs)),
            Clock, Llm,
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, TokenBudget, StartGreetingMode.Model)),
            new CapturingLogger<DistillPipeline>(Logs), Time);
    }

    internal static async Task<SourceAccount> ReadAccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == AccountId);
    }

    internal static async Task<List<MessageRef>> RefsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageRefs.AsNoTracking().OrderBy(message => message.ExternalId).ToListAsync();
    }

    internal static async Task<List<ChatCursor>> CursorsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.ChatCursors.AsNoTracking().ToListAsync();
    }

    public void Dispose() => Server.Dispose();
}
