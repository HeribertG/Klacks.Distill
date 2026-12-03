// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.HackerNews;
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
/// One Hacker News account on the test database read by the real pipeline, chat pass and Hacker News reader against the in-memory API
/// (<see cref="FakeHackerNewsServer"/>): a movable clock, a fake distiller, the captured log of every component, and helpers to seed
/// the account, the owner's own items and the replies. Every run uses a context of its own. The account is connected two days before
/// the start time, so replies from the hours before the start are not backlog.
/// </summary>
internal sealed class HackerNewsPipelineRig : IDisposable
{
    internal const string DefaultOwner = "owner";
    internal const string Other = "anna";
    internal const string Title = "Show HN: a tool";
    internal const long Story = 1001;
    internal const long OwnComment = 2001;
    internal const long OtherStory = 900;
    internal const int ReplyBase = 5000;
    internal const int ConnectedDaysBefore = 2;
    internal const int Budget = 100000;

    internal static readonly DateTime Start = new(2026, 12, 2, 8, 0, 0, DateTimeKind.Utc);
    internal static readonly Guid AccountId = Guid.Parse("77777777-7777-7777-7777-777777777777");

    internal HackerNewsPipelineRig(string owner = DefaultOwner)
    {
        Owner = owner;
        Clock = new MovableClock(Start);
        Time = new ManualTimeProvider(new DateTimeOffset(Start));
        Server = new FakeHackerNewsServer(owner);
        Distiller = new FakeDistiller();
        Logs = new LogCapture();
    }

    internal string Owner { get; }

    internal FakeHackerNewsServer Server { get; }

    internal FakeDistiller Distiller { get; }

    internal LogCapture Logs { get; }

    internal FakeLlmProviderFactory Llm { get; } = new();

    internal int TokenBudget { get; set; } = Budget;

    internal MovableClock Clock { get; }

    internal ManualTimeProvider Time { get; }

    internal static long ReplyId(int number) => ReplyBase + number;

    internal static string ExternalId(int number, long parent = Story) =>
        HackerNewsId.BuildExternalId(ReplyId(number).ToString(CultureInfo.InvariantCulture), parent.ToString(CultureInfo.InvariantCulture));

    internal void AddStory(long id = Story, DateTime? created = null, string title = Title, params long[] kids) =>
        Server.AddOwn(id, HackerNewsTestJson.Story(id, Owner, created ?? Start.AddDays(-1), title, kids));

    internal void AddOwnComment(long id, long parent, DateTime? created = null, params long[] kids) =>
        Server.AddOwn(id, HackerNewsTestJson.Comment(id, Owner, parent, created ?? Start.AddDays(-1), "my own words", kids));

    internal void AddReply(
        int number, long parent = Story, string by = Other, DateTime? created = null, string text = "<p>Nice work</p>", long[]? kids = null,
        bool deleted = false, bool dead = false) =>
        Server.AddItem(
            ReplyId(number),
            HackerNewsTestJson.Comment(ReplyId(number), by, parent, created ?? Start.AddHours(-1).AddSeconds(number), text, kids, deleted, dead));

    internal void AddStoryWithReplies(int from, int to)
    {
        AddStory(kids: Enumerable.Range(from, to - from + 1).Select(ReplyId).ToArray());
        for (var number = from; number <= to; number++)
        {
            AddReply(number);
        }
    }

    internal async Task SeedAccountAsync(
        SourceProcessingMode mode = SourceProcessingMode.Distill, bool previewEnabled = true, DateTime? connectedUtc = null)
    {
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = AccountId, Kind = SourceKind.HackerNews, AuthKind = SourceAuthKind.PublicProfile, DisplayName = "Hacker News",
            Host = string.Empty, Port = 0, UseSsl = false, UserName = Owner, ProtectedSecret = string.Empty, Folder = string.Empty,
            IsEnabled = true, CreatedUtc = connectedUtc ?? Start.AddDays(-ConnectedDaysBefore), ExternalUserId = Owner,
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
            var http = new HttpClient(Server.Handler, disposeHandler: false);
            NetworkHttpClientSetup.ApplyDefaultHeaders(http, HackerNewsApiConstants.ClientOptions);
            return http;
        });
        var client = new HackerNewsApiClient(factory, HackerNewsApiConstants.ClientOptions, new CapturingLogger<HackerNewsApiClient>(Logs));
        var reader = new HackerNewsChatReader(client, Clock, new CapturingLogger<HackerNewsChatReader>(Logs));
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
                accounts, new DataProtectionSecretProtector(new EphemeralDataProtectionProvider()), Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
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
