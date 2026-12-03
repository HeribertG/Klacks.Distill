// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Persistence;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// Slack: after the purge removed a reference, a conversation cursor that is lost and re-created reads the conversation from the
/// retention floor, not from the account's connection time, so the old message is not asked for; and when Slack delivers it anyway,
/// the reader's own cursor drops it. No reference and no note come back.
/// </summary>
[TestFixture]
public class NotePurgeSlackReplayTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string TeamId = "T0TEAM01";
    private const string Conversation = "D0DM00001";
    private const string OldestField = "oldest";

    private static readonly DateTime Start = new(2026, 12, 1, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Connected = Start.AddSeconds(SlackDefaults.BacklogBoundaryClockMarginSeconds);
    private static readonly DateTime FirstPass = Connected.AddMinutes(5);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<object> _history = [];
    private bool _ignoreOldest;
    private FakeSlackHttpHandler _slack = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private DataProtectionSecretProtector _protector = null!;

    [SetUp]
    public async Task SetUp()
    {
        _history.Clear();
        _ignoreOldest = false;
        await TestDatabase.ResetAsync();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _clock = new MovableClock(FirstPass);
        _time = new ManualTimeProvider(new DateTimeOffset(Start));
        _slack = new FakeSlackHttpHandler();
        _slack.On(SlackApiMethods.UsersConversations, _ => FakeSlackAnswer.Json(SlackJson.Conversations(null, SlackJson.Im(Conversation, Anna))));
        _slack.On(SlackApiMethods.ConversationsHistory, request =>
        {
            var oldest = _ignoreOldest ? null : request.Form.GetValueOrDefault(OldestField);
            return FakeSlackAnswer.Json(SlackJson.History(null, _history.Where(message => SlackTimestamp.IsNewer(TsOf(message), oldest)).ToArray()));
        });
        _slack.On(SlackApiMethods.SearchMessages, _ => FakeSlackAnswer.Json(SlackJson.Search(1, 1)));
        _slack.On(SlackApiMethods.UsersInfo, _ => FakeSlackAnswer.Json(SlackJson.User(null, "Anna Example", "anna")));
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Connected, ExternalTeamId = TeamId, ExternalUserId = Self,
        });
        await context.SaveChangesAsync();
    }

    [TearDown]
    public void TearDown() => _slack.Dispose();

    [Test]
    public async Task A_message_slack_could_deliver_again_after_the_purge_is_not_asked_for_and_not_noted_again()
    {
        await NoteThenPurgeAndLoseTheCursorsAsync();

        var requestsBefore = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Count;
        await RunPassAsync();

        var asked = _slack.RequestsFor(SlackApiMethods.ConversationsHistory);
        asked.Count.ShouldBeGreaterThan(requestsBefore);
        asked[^1].Form[OldestField].ShouldBe(SlackTimestamp.FromUtc(_clock.UtcNow.AddDays(-PipelineDefaults.NoteRetentionDays)));
        await NothingCameBackAsync();
    }

    [Test]
    public async Task A_message_slack_delivers_again_in_spite_of_oldest_is_dropped_by_the_readers_own_cursor()
    {
        await NoteThenPurgeAndLoseTheCursorsAsync();
        _ignoreOldest = true;

        var result = await RunPassAsync();

        result.Fetched.ShouldBe(0);
        await NothingCameBackAsync();
    }

    private async Task NoteThenPurgeAndLoseTheCursorsAsync()
    {
        _history.Add(SlackJson.Message(SlackTimestamp.FromUtc(Start.AddMinutes(5)), Anna, "hello text-marker-3e8a"));
        await RunPassAsync();
        (await PurgeSeed.NoteCountAsync()).ShouldBe(1);

        _clock.UtcNow = FirstPass.AddDays(PipelineDefaults.NoteRetentionDays + 1);
        (await PurgeAsync()).ShouldBe(new NotePurgeResult(1, 1, 0));
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        await using var lost = TestDatabase.CreateContext();
        await lost.Database.ExecuteSqlRawAsync("DELETE FROM chat_cursor");
    }

    private static async Task NothingCameBackAsync()
    {
        (await PurgeSeed.NoteCountAsync()).ShouldBe(0);
        (await PurgeSeed.RefsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.SourceAccounts.AsNoTracking().SingleAsync()).LastError.ShouldBeNull();
    }

    private async Task<PipelineRunResult> RunPassAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await CreatePipeline(context).RunOnceAsync(CancellationToken.None);
    }

    private async Task<NotePurgeResult> PurgeAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new NotePurgeService(
            new MessagePurgeRepository(context), _clock, Options.Create(new DistillOptions { NotePurgeEnabled = true }),
            NullLogger<NotePurgeService>.Instance, batchPause: TimeSpan.Zero).PurgeAsync(CancellationToken.None);
    }

    private DistillPipeline CreatePipeline(DistillDbContext context)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        var reader = new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), _clock, NullLogger<SlackChatReader>.Instance);
        var accounts = new SourceAccountRepository(context);
        return new DistillPipeline(
            accounts, new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(), reader,
            new ChatCursorRepository(context), new FakeDistiller(), new FakeBulkChecker(),
            new MailboxCredentialResolver(
                accounts, _protector, Substitute.For<IMicrosoftTokenClient>(), new InMemoryMicrosoftAccessTokenCache(TimeProvider.System),
                Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }), NullLogger<MailboxCredentialResolver>.Instance),
            _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance, _time);
    }

    private static string TsOf(object message) => (string)((Dictionary<string, object?>)message)["ts"]!;
}
