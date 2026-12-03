// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json.Nodes;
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
using Klacks.Distill.Api.Infrastructure.Misskey;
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
/// One or two Misskey accounts on the test database read by the real pipeline, chat pass and Misskey reader against the in-memory
/// server (<see cref="StrictMisskeyServer"/>, behind the application's own read-only request guard): a movable clock, a fake
/// distiller, the captured log of every component, and helpers to seed an account and to add a notification together with its note
/// or a chat message. Every run uses a context of its own. The account is connected two days before the start time, so items from the
/// hours before the start are not backlog.
/// </summary>
internal sealed class MisskeyPipelineRig : IDisposable
{
    internal const string OwnId = MisskeyTestJson.OwnUserId;
    internal const string Token = FakeMisskeyHost.DefaultToken;
    internal const string DefaultHost = StrictMisskeyServer.DefaultHost;
    internal const string SecondHost = "other-server.example";
    internal const string Author = "alice";
    internal const int ConnectedDaysBefore = 2;
    internal const int Budget = 100000;

    internal static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    internal static readonly Guid AccountId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    internal static readonly Guid SecondAccountId = Guid.Parse("88888888-8888-8888-8888-888888888888");

    internal MisskeyPipelineRig()
    {
        Clock = new MovableClock(Start);
        Time = new ManualTimeProvider(new DateTimeOffset(Start));
        Protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        Server = new StrictMisskeyServer();
        Distiller = new FakeDistiller();
        Logs = new LogCapture();
    }

    internal StrictMisskeyServer Server { get; }

    internal FakeMisskeyHost Host => Server.Host();

    internal FakeDistiller Distiller { get; }

    internal LogCapture Logs { get; }

    internal FakeLlmProviderFactory Llm { get; } = new();

    internal int TokenBudget { get; set; } = Budget;

    internal MovableClock Clock { get; }

    internal ManualTimeProvider Time { get; }

    internal DataProtectionSecretProtector Protector { get; }

    internal static string Id(int number) => "9a" + number.ToString("D8", CultureInfo.InvariantCulture);

    internal static string NoteId(int number) => "9n" + number.ToString("D8", CultureInfo.InvariantCulture);

    internal static string ChatId(int number) => "9c" + number.ToString("D8", CultureInfo.InvariantCulture);

    internal static string NoteExternalId(int number) => MisskeyExternalId.ForNote(NoteId(number));

    internal static string ChatExternalId(int number) => MisskeyExternalId.ForChat(ChatId(number));

    internal static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    internal static JsonObject Notification(
        int number, string type = "mention", DateTime? created = null, string text = "Hello owner", string visibility = "public",
        string? replyId = null)
    {
        var time = Iso(created ?? Start.AddHours(-1).AddSeconds(number));
        return MisskeyTestJson.NotificationNode(
            Id(number), type, MisskeyTestJson.NoteNode(NoteId(number), text: text, visibility: visibility, replyId: replyId, created: time), time);
    }

    internal static JsonObject ChatMessage(int number, DateTime? created = null, string text = "Hello owner", string? toRoomId = null) =>
        MisskeyTestJson.ChatMessageNode(ChatId(number), text: text, toRoomId: toRoomId, created: Iso(created ?? Start.AddHours(-1).AddSeconds(number)));

    internal void Add(
        int number, string type = "mention", DateTime? created = null, string text = "Hello owner", string visibility = "public",
        FakeMisskeyHost? host = null) =>
        (host ?? Host).Lists.Add(Notification(number, type, created, text, visibility, type == "reply" ? NoteId(number + 1000) : null));

    internal void AddChat(int number, DateTime? created = null, string text = "Hello owner", FakeMisskeyHost? host = null) =>
        (host ?? Host).Lists.AddChat(ChatMessage(number, created, text));

    internal void AddMentions(int from, int to)
    {
        for (var number = from; number <= to; number++)
        {
            Add(number);
        }
    }

    internal async Task SeedAccountAsync(
        SourceProcessingMode mode = SourceProcessingMode.NotifyOnly, bool previewEnabled = true, DateTime? connectedUtc = null,
        string host = DefaultHost, Guid? id = null, string token = Token)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id ?? AccountId, Kind = SourceKind.Misskey, AuthKind = SourceAuthKind.MisskeyToken, DisplayName = "Server", Host = host,
            Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = FakeMisskeyHost.OwnName, ProtectedSecret = Protector.Protect(token),
            IsEnabled = true, CreatedUtc = connectedUtc ?? Start.AddDays(-ConnectedDaysBefore), ExternalUserId = OwnId,
            ProcessingMode = mode, NotifyPreviewEnabled = previewEnabled, IncludeBotMessages = true,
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
            var guard = new ReadOnlyRequestGuardHandler(MisskeyApiPaths.AllowList, MisskeyApiPaths.NoQueryKeys) { InnerHandler = Server };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, MisskeyApiConstants.ClientOptions);
            return http;
        });
        var client = new MisskeyApiClient(factory, MisskeyApiConstants.ClientOptions, new CapturingLogger<MisskeyApiClient>(Logs));
        var reader = new MisskeyChatReader(client, Clock, new CapturingLogger<MisskeyChatReader>(Logs));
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

    internal static async Task<SourceAccount> ReadAccountAsync(Guid? id = null)
    {
        await using var context = TestDatabase.CreateContext();
        var accountId = id ?? AccountId;
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == accountId);
    }

    internal static async Task<List<MessageRef>> RefsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageRefs.AsNoTracking().OrderBy(message => message.ExternalId).ToListAsync();
    }

    internal static async Task<List<ChatCursor>> CursorsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.ChatCursors.AsNoTracking().OrderBy(cursor => cursor.ConversationId).ToListAsync();
    }

    public void Dispose() => Server.Close();
}
