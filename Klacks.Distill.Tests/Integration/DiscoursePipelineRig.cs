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
using Klacks.Distill.Api.Infrastructure.Discourse;
using Klacks.Distill.Api.Infrastructure.Identity;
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
/// One or two Discourse accounts on the test database read by the real pipeline, chat pass and Discourse reader against the in-memory
/// forum (<see cref="FakeDiscourseServer"/>, behind the application's own read-only request guard): a movable clock, a fake
/// distiller, the captured log of every component, and helpers to seed an account and to add a notification together with its post.
/// Every run uses a context of its own. The account is connected two days before the start time, so notifications from the hours
/// before the start are not backlog.
/// </summary>
internal sealed class DiscoursePipelineRig : IDisposable
{
    internal const string OwnId = FakeDiscourseServer.OwnerId;
    internal const string Key = FakeDiscourseAuthorisationHandler.Key;
    internal const string ClientId = "fedcba9876543210fedcba9876543210";
    internal const string DefaultHost = FakeDiscourseServer.DefaultHost;
    internal const string SecondHost = "other-forum.example";
    internal const string TopicTitle = "Topic title";
    internal const string Author = "alice";
    internal const int IdBase = 10000;
    internal const int PostBase = 50000;
    internal const int ConnectedDaysBefore = 2;
    internal const int Budget = 100000;

    internal static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    internal static readonly Guid AccountId = Guid.Parse("77777777-7777-7777-7777-777777777777");
    internal static readonly Guid SecondAccountId = Guid.Parse("88888888-8888-8888-8888-888888888888");

    internal DiscoursePipelineRig()
    {
        Clock = new MovableClock(Start);
        Time = new ManualTimeProvider(new DateTimeOffset(Start));
        Protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        Server = new FakeDiscourseServer();
        Distiller = new FakeDistiller();
        Logs = new LogCapture();
    }

    internal FakeDiscourseServer Server { get; }

    internal FakeDiscourseForum Forum => Server.Forum();

    internal FakeDistiller Distiller { get; }

    internal LogCapture Logs { get; }

    internal FakeLlmProviderFactory Llm { get; } = new();

    internal int TokenBudget { get; set; } = Budget;

    internal MovableClock Clock { get; }

    internal ManualTimeProvider Time { get; }

    internal DataProtectionSecretProtector Protector { get; }

    internal static string Id(int number) => (IdBase + number).ToString(CultureInfo.InvariantCulture);

    internal static string PostId(int number) => (PostBase + number).ToString(CultureInfo.InvariantCulture);

    internal static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

    internal static JsonObject Note(
        int number, int type = DiscourseNotificationTypes.Mentioned, DateTime? created = null, string author = Author, string title = TopicTitle) =>
        DiscourseTestJson.NotificationNode(
            IdBase + number, type, PostBase + number, author, title, Iso(created ?? Start.AddHours(-1).AddSeconds(number)), author);

    internal void Add(
        int number, int type = DiscourseNotificationTypes.Mentioned, DateTime? created = null, string text = "Hello owner",
        string author = Author, string title = TopicTitle, FakeDiscourseForum? forum = null)
    {
        var target = forum ?? Forum;
        target.Add(Note(number, type, created, author, title));
        target.AddPost(PostBase + number, author, text);
    }

    internal void AddMentions(int from, int to)
    {
        for (var number = from; number <= to; number++)
        {
            Add(number);
        }
    }

    internal async Task SeedAccountAsync(
        SourceProcessingMode mode = SourceProcessingMode.NotifyOnly, bool previewEnabled = true, DateTime? connectedUtc = null,
        string host = DefaultHost, Guid? id = null)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = id ?? AccountId, Kind = SourceKind.Discourse, AuthKind = SourceAuthKind.DiscourseUserApiKey, DisplayName = "Forum", Host = host,
            Port = NetworkDefaults.HttpsPort, UseSsl = true, UserName = FakeDiscourseServer.OwnerName, ProtectedSecret = Protector.Protect(Key),
            IsEnabled = true, CreatedUtc = connectedUtc ?? Start.AddDays(-ConnectedDaysBefore), ExternalUserId = OwnId, ExternalTeamId = ClientId,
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
            var guard = new ReadOnlyRequestGuardHandler(DiscourseApiPaths.AllowList, DiscourseApiPaths.NoQueryKeys) { InnerHandler = Server };
            var http = new HttpClient(guard, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, DiscourseApiConstants.ClientOptions);
            return http;
        });
        var client = new DiscourseApiClient(factory, DiscourseApiConstants.ClientOptions, new CapturingLogger<DiscourseApiClient>(Logs));
        var reader = new DiscourseChatReader(client, Clock, new CapturingLogger<DiscourseChatReader>(Logs));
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
        return await context.ChatCursors.AsNoTracking().ToListAsync();
    }

    public void Dispose() => Server.Close();
}
