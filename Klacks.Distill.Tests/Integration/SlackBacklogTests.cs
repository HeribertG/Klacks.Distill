// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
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
/// The backlog rule of a Slack account, over whole passes on the test database with a fake Slack: the boundary comes from the moment
/// the account was connected and is fixed at the first pass attempt, which runs a few minutes later; at most
/// <see cref="SlackDefaults.FirstRunBacklogMessages"/> messages from the seven days before it are ever captured, newest first among
/// those reached; the later messages these tests send arrive, whatever stopped or broke an earlier pass. Times are minutes before or
/// after the boundary (<c>Start</c>).
/// </summary>
[TestFixture]
public class SlackBacklogTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string Bob = "U0BOBB01";
    private const string TeamId = "T0TEAM01";
    private const string MentionChannel = "C0MEN0001";
    private const string MentionQueryStart = "<@U0SELF01>";
    private const int SearchPageSize = 100;
    private const int LaterPasses = 6;

    private const int FirstPassMinutesAfterConnecting = 5;

    private static readonly DateTime Start = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Connected = Start.AddSeconds(SlackDefaults.BacklogBoundaryClockMarginSeconds);
    private static readonly DateTime FirstPass = Connected.AddMinutes(FirstPassMinutesAfterConnecting);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private readonly List<string> _directs = [];
    private readonly Dictionary<string, List<object>> _history = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<object>> _replies = new(StringComparer.Ordinal);
    private readonly List<string> _mentionTs = [];
    private readonly HashSet<string> _rateLimitedHistory = new(StringComparer.Ordinal);

    private DistillDbContext _context = null!;
    private FakeSlackHttpHandler _slack = null!;
    private MovableClock _clock = null!;
    private ManualTimeProvider _time = null!;
    private DataProtectionSecretProtector _protector = null!;
    private Action? _onReplies;
    private Action<string>? _onHistory;
    private bool _tokenRefused;
    private bool _searchRefused;

    [SetUp]
    public async Task SetUp()
    {
        _directs.Clear();
        _history.Clear();
        _replies.Clear();
        _mentionTs.Clear();
        _rateLimitedHistory.Clear();
        _onReplies = null;
        _onHistory = null;
        _tokenRefused = false;
        _searchRefused = false;
        await TestDatabase.ResetAsync();
        _context = TestDatabase.CreateContext();
        _protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        _clock = new MovableClock(FirstPass);
        _time = new ManualTimeProvider(new DateTimeOffset(Start));
        _slack = new FakeSlackHttpHandler();
        _slack.On(SlackApiMethods.UsersConversations, _ => _tokenRefused
            ? FakeSlackAnswer.Error("token_revoked")
            : FakeSlackAnswer.Json(SlackJson.Conversations(null, _directs.Select(id => SlackJson.Im(id, Anna)).ToArray())));
        _slack.On(SlackApiMethods.ConversationsHistory, AnswerHistory);
        _slack.On(SlackApiMethods.ConversationsReplies, request =>
        {
            _onReplies?.Invoke();
            return FakeSlackAnswer.Json(SlackJson.Replies(
                _replies.TryGetValue(request.Form["channel"], out var thread) ? thread.ToArray() : []));
        });
        _slack.On(SlackApiMethods.SearchMessages, request => _searchRefused
            ? FakeSlackAnswer.Error("missing_scope")
            : FakeSlackAnswer.Json(
                request.Form["query"].StartsWith(MentionQueryStart, StringComparison.Ordinal)
                    ? MentionPage(int.Parse(request.Form["page"]))
                    : SlackJson.Search(1, 1)));
        _slack.On(SlackApiMethods.UsersInfo, request => FakeSlackAnswer.Json(SlackJson.User(null, $"Name {request.Form["user"]}", "x")));
        _context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = _protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Connected, ExternalTeamId = TeamId, ExternalUserId = Self,
        });
        await _context.SaveChangesAsync();
    }

    [TearDown]
    public async Task TearDown()
    {
        _slack.Dispose();
        await _context.DisposeAsync();
    }

    [Test]
    public async Task A_time_limit_inside_the_first_mention_walk_loses_none_of_the_newest_and_every_later_mention_arrives()
    {
        const int OldMentions = 100;
        const int NewMentions = 30;
        const int CancelAtCall = 11;
        _mentionTs.AddRange(Enumerable.Range(1, OldMentions).Select(Before));
        var calls = 0;
        _onReplies = () =>
        {
            if (++calls == CancelAtCall)
            {
                _time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            }
        };

        await RunAsync();
        _onReplies = null;
        _clock.UtcNow = Start.AddHours(1);
        _mentionTs.AddRange(Enumerable.Range(1, NewMentions).Select(After));
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Where(IsBacklog).ShouldBe(
            Enumerable.Range(1, SlackDefaults.FirstRunBacklogMessages).Select(minutes => Mention(Before(minutes))), ignoreOrder: true);
        stored.Where(id => !IsBacklog(id)).ShouldBe(Enumerable.Range(1, NewMentions).Select(minutes => Mention(After(minutes))), ignoreOrder: true);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task Conversations_the_first_pass_did_not_reach_bring_no_old_week_later_but_their_new_messages_arrive()
    {
        const int Conversations = 70;
        foreach (var number in Enumerable.Range(1, Conversations))
        {
            var id = $"D0C{number:D5}";
            _directs.Add(id);
            _history[id] = [SlackJson.Message(Before(number), Anna, $"old {number}")];
        }

        await RunAsync();
        var polled = _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Select(request => request.Form["channel"]).ToHashSet();
        var unreached = _directs.Where(id => !polled.Contains(id)).ToList();
        unreached.ShouldNotBeEmpty();
        _clock.UtcNow = Start.AddHours(1);
        var fresh = SlackJson.Message(After(5), Anna, "new");
        _history[unreached[0]].Insert(0, fresh);
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Count(IsBacklog).ShouldBeLessThanOrEqualTo(SlackDefaults.FirstRunBacklogMessages);
        stored.ShouldNotContain(id => IsBacklog(id) && unreached.Contains(ChannelOf(id)));
        stored.ShouldContain(ChatMessageId.Build(unreached[0], After(5)));
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(stored.Count(IsBacklog));
    }

    [Test]
    public async Task A_first_pass_stopped_before_the_mention_step_brings_no_old_week_of_mentions_beyond_the_budget_later()
    {
        const int OldMentions = 80;
        const int OldDirectMessages = 5;
        _directs.AddRange(["D0AAAA01", "D0BBBB01"]);
        _history["D0AAAA01"] = Enumerable.Range(1, OldDirectMessages).Select(minutes => SlackJson.Message(Before(minutes), Anna, "dm")).ToList();
        _history["D0BBBB01"] = [];
        _rateLimitedHistory.Add("D0BBBB01");
        _mentionTs.AddRange(Enumerable.Range(10, OldMentions).Select(Before));

        await RunAsync();
        _slack.RequestsFor(SlackApiMethods.SearchMessages).ShouldBeEmpty();
        _rateLimitedHistory.Clear();
        _clock.UtcNow = Start.AddHours(1);
        _mentionTs.Add(After(3));
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Count(IsBacklog).ShouldBeLessThanOrEqualTo(SlackDefaults.FirstRunBacklogMessages);
        stored.ShouldContain(Mention(After(3)));
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(stored.Count(IsBacklog));
    }

    [Test]
    public async Task A_pass_that_breaks_before_its_cursors_are_saved_does_not_start_a_new_first_run_and_every_later_message_arrives()
    {
        const int OldMessages = 30;
        const int StoredBeforeTheFailure = 10;
        const int NewMessages = 60;
        const string Conversation = "D0CONV01";
        _directs.Add(Conversation);
        _history[Conversation] = Enumerable.Range(1, OldMessages).Select(minutes => SlackJson.Message(Before(minutes), Anna, "old")).ToList();
        var failing = new FailOnceMessageRepository(
            new MessageRepository(_context), FailOnceMessageRepository.Target.FirstRefAdd, StoredBeforeTheFailure);

        await RunAsync(failing);
        (await StoredExternalIdsAsync()).Count.ShouldBe(StoredBeforeTheFailure);
        (await _context.ChatCursors.AsNoTracking().CountAsync()).ShouldBe(0);
        _clock.UtcNow = Start.AddHours(2);
        _history[Conversation].InsertRange(
            0, Enumerable.Range(1, NewMessages).Reverse().Select(minutes => SlackJson.Message(After(minutes), Anna, "new")));
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Where(id => !IsBacklog(id)).ShouldBe(
            Enumerable.Range(1, NewMessages).Select(minutes => ChatMessageId.Build(Conversation, After(minutes))), ignoreOrder: true);
        var account = await AccountAsync();
        account.ChatBacklogBoundaryUtc.ShouldBe(Start);
        account.ChatBacklogTaken.ShouldBe(stored.Count(IsBacklog));
    }

    [Test]
    public async Task A_token_refused_on_the_first_attempt_keeps_its_boundary_and_its_backlog_window_after_the_renewal()
    {
        const string Conversation = "D0CONV01";
        var inside = Start.AddDays(-6);
        var outside = Start.AddDays(-SlackDefaults.InitialBackfillDays).AddHours(-1);
        var afterwards = Start.AddDays(1);
        _tokenRefused = true;
        _directs.Add(Conversation);
        _history[Conversation] =
        [
            SlackJson.Message(SlackTimestamp.FromUtc(afterwards), Anna, "after"),
            SlackJson.Message(SlackTimestamp.FromUtc(inside), Anna, "inside"),
            SlackJson.Message(SlackTimestamp.FromUtc(outside), Anna, "outside"),
        ];

        await RunAsync();
        var refused = await AccountAsync();
        refused.NeedsSignIn.ShouldBeTrue();
        _tokenRefused = false;
        await using (var renew = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(renew).SaveRenewedSlackTokenAsync(SlackAccount, TeamId, Self, _protector.Protect(Token), CancellationToken.None))
                .ShouldBeTrue();
        }

        _clock.UtcNow = Start.AddDays(3);
        await RunLaterPassesAsync();

        (await StoredExternalIdsAsync()).ShouldBe(
            [ChatMessageId.Build(Conversation, SlackTimestamp.FromUtc(inside)), ChatMessageId.Build(Conversation, SlackTimestamp.FromUtc(afterwards))],
            ignoreOrder: true);
        refused.ChatBacklogBoundaryUtc.ShouldBe(Start);
        (await AccountAsync()).ChatBacklogBoundaryUtc.ShouldBe(Start);
    }

    [Test]
    public async Task Of_120_older_messages_across_direct_messages_threads_and_mentions_exactly_50_are_captured_in_turns_and_counted()
    {
        const int Candidates = 120;
        const int Kinds = 3;
        const int ThreadParentMinutes = 300;
        const string Conversation = "D0CONV01";
        var parentTs = Before(ThreadParentMinutes);
        var minutes = Enumerable.Range(1, Candidates).ToList();
        _directs.Add(Conversation);
        _history[Conversation] = minutes.Where(minute => minute % Kinds == 0)
            .Select(minute => SlackJson.Message(Before(minute), Anna, "dm"))
            .Append(SlackJson.Message(parentTs, Self, "my question", parentTs, Candidates / Kinds))
            .ToList();
        _replies[Conversation] = minutes.Where(minute => minute % Kinds == 1).Reverse()
            .Select(minute => SlackJson.Message(Before(minute), Bob, "reply", parentTs))
            .Prepend(SlackJson.Message(parentTs, Self, "my question", parentTs, Candidates / Kinds))
            .ToList();
        _mentionTs.AddRange(minutes.Where(minute => minute % Kinds == 2).Select(Before));

        await RunAsync();
        _clock.UtcNow = Start.AddHours(1);
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        const int PerConversation = SlackDefaults.FirstRunBacklogMessages / 2;
        var expected = minutes.Where(minute => minute % Kinds != 2).Take(PerConversation)
            .Select(minute => ChatMessageId.Build(Conversation, Before(minute)))
            .Concat(minutes.Where(minute => minute % Kinds == 2).Take(PerConversation).Select(minute => Mention(Before(minute))));
        stored.Where(IsBacklog).ShouldBe(expected, ignoreOrder: true);
        stored.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task Bot_messages_from_before_the_boundary_use_the_backlog_budget_like_any_other_and_a_later_one_arrives()
    {
        const string Conversation = "D0APP001";
        const string AppUser = "U0APPBOT";
        const int OldBotMessages = SlackDefaults.FirstRunBacklogMessages + 10;
        _directs.Add(Conversation);
        _history[Conversation] = Enumerable.Range(1, OldBotMessages)
            .Select(minutes => SlackJson.Message(Before(minutes), AppUser, "old alert", botId: "B0APP001", botProfileName: "CI Bot"))
            .ToList();

        await RunAsync();
        _clock.UtcNow = Start.AddHours(1);
        _history[Conversation].Add(SlackJson.Message(After(30), AppUser, "new alert", botId: "B0APP001", botProfileName: "CI Bot"));
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Where(IsBacklog).ShouldBe(
            Enumerable.Range(1, SlackDefaults.FirstRunBacklogMessages).Select(minutes => ChatMessageId.Build(Conversation, Before(minutes))),
            ignoreOrder: true);
        stored.Where(id => !IsBacklog(id)).ShouldBe([ChatMessageId.Build(Conversation, After(30))]);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_flood_of_app_messages_in_one_conversation_does_not_delay_a_person_in_another_and_drains_without_loss_or_duplicates()
    {
        const string Flood = "D0APP001";
        const string Person = "D0HUMN01";
        const string AppUser = "U0APPBOT";
        const int FloodMessages = 400;
        const int PersonMinutes = FloodMessages + 10;
        _directs.AddRange([Flood, Person]);
        _history[Flood] = Enumerable.Range(1, FloodMessages).Reverse()
            .Select(minutes => SlackJson.Message(After(minutes), AppUser, "alert", botId: "B0APP001", botProfileName: "CI Bot"))
            .ToList();
        _history[Person] = [SlackJson.Message(After(PersonMinutes), Anna, "can you look at this")];
        _clock.UtcNow = Start.AddDays(1);

        await RunAsync();

        (await StoredExternalIdsAsync()).ShouldContain(ChatMessageId.Build(Person, After(PersonMinutes)));
        await RunUntilNothingNewAsync();
        var stored = await StoredExternalIdsAsync();
        stored.Count.ShouldBe(FloodMessages + 1);
        stored.ShouldBe(
            Enumerable.Range(1, FloodMessages).Select(minutes => ChatMessageId.Build(Flood, After(minutes)))
                .Append(ChatMessageId.Build(Person, After(PersonMinutes))),
            ignoreOrder: true);
        (await NoteCountAsync()).ShouldBe(FloodMessages + 1);
    }

    [Test]
    public async Task Sixty_app_alerts_before_the_boundary_leave_room_in_the_backlog_budget_for_five_messages_of_a_person()
    {
        const string Alerts = "D0APP001";
        const string Person = "D0HUMN01";
        const string AppUser = "U0APPBOT";
        const int AlertMessages = 60;
        const int PersonMessages = 5;
        const int PersonFirstMinutes = 100;
        _directs.AddRange([Alerts, Person]);
        _history[Alerts] = Enumerable.Range(1, AlertMessages)
            .Select(minutes => SlackJson.Message(Before(minutes), AppUser, "alert", botId: "B0APP001", botProfileName: "CI Bot"))
            .ToList();
        var personMinutes = Enumerable.Range(PersonFirstMinutes, PersonMessages).ToList();
        _history[Person] = personMinutes.Select(minutes => SlackJson.Message(Before(minutes), Anna, "old question")).ToList();

        await RunAsync();
        _clock.UtcNow = Start.AddHours(1);
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.ShouldAllBe(id => IsBacklog(id));
        stored.Where(id => ChannelOf(id) == Person).ShouldBe(
            personMinutes.Select(minutes => ChatMessageId.Build(Person, Before(minutes))), ignoreOrder: true);
        stored.Count.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        stored.Where(id => ChannelOf(id) == Alerts).ShouldBe(
            Enumerable.Range(1, SlackDefaults.FirstRunBacklogMessages - PersonMessages).Select(minutes => ChatMessageId.Build(Alerts, Before(minutes))),
            ignoreOrder: true);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_pass_cut_by_the_time_limit_while_conversations_share_the_pass_loses_nothing_in_the_later_passes()
    {
        const string Flood = "D0APP001";
        const string First = "D0HUMN01";
        const string Second = "D0HUMN02";
        const string AppUser = "U0APPBOT";
        const int FloodMessages = 120;
        const int PersonMessages = 3;
        _directs.AddRange([Flood, First, Second]);
        _history[Flood] = Enumerable.Range(1, FloodMessages).Reverse()
            .Select(minutes => SlackJson.Message(After(minutes), AppUser, "alert", botId: "B0APP001", botProfileName: "CI Bot"))
            .ToList();
        _history[First] = Enumerable.Range(1, PersonMessages).Reverse()
            .Select(minutes => SlackJson.Message(After(FloodMessages + minutes), Anna, "first")).ToList();
        _history[Second] = Enumerable.Range(1, PersonMessages).Reverse()
            .Select(minutes => SlackJson.Message(After(FloodMessages + minutes), Bob, "second")).ToList();
        _clock.UtcNow = Start.AddDays(1);
        _onHistory = channel =>
        {
            if (channel == Second)
            {
                _time.Advance(SlackDefaults.AccountReadTimeLimit + TimeSpan.FromSeconds(1));
            }
        };

        await RunAsync();
        _onHistory = null;
        var afterTheCut = await StoredExternalIdsAsync();
        afterTheCut.ShouldContain(id => ChannelOf(id) == First);
        afterTheCut.ShouldNotContain(id => ChannelOf(id) == Second);
        (await AccountAsync()).LastError.ShouldBe(SourceAccountErrors.SlackRateLimited);
        await RunUntilNothingNewAsync();

        var stored = await StoredExternalIdsAsync();
        stored.Count.ShouldBe(FloodMessages + 2 * PersonMessages);
        stored.Distinct().Count().ShouldBe(stored.Count);
        (await NoteCountAsync()).ShouldBe(FloodMessages + 2 * PersonMessages);
    }

    [Test]
    public async Task Bot_messages_switched_on_after_the_account_list_was_loaded_are_read_in_the_same_pass()
    {
        const string Conversation = "D0APP001";
        await using (var setup = TestDatabase.CreateContext())
        {
            (await new SourceAccountRepository(setup).SaveProcessingModeAsync(
                SlackAccount, SourceProcessingMode.Distill, true, false, CancellationToken.None)).ShouldBeTrue();
        }

        _directs.Add(Conversation);
        _history[Conversation] = [SlackJson.Message(After(10), "U0APPBOT", "alert", botId: "B0APP001", botProfileName: "CI Bot")];
        _clock.UtcNow = Start.AddHours(1);
        var switching = new KnownSinceRecordingMessageRepository(new MessageRepository(_context))
        {
            BeforeTheRead = async () =>
            {
                await using var context = TestDatabase.CreateContext();
                (await new SourceAccountRepository(context).SaveProcessingModeAsync(
                    SlackAccount, SourceProcessingMode.Distill, true, true, CancellationToken.None)).ShouldBeTrue();
            },
        };

        await RunAsync(switching);

        switching.BeforeTheRead.ShouldBeNull();
        (await StoredExternalIdsAsync()).ShouldBe([ChatMessageId.Build(Conversation, After(10))]);
    }

    [Test]
    public async Task An_account_disabled_after_the_account_list_was_loaded_makes_no_slack_call_and_writes_no_cursor_or_state()
    {
        await using (var setup = TestDatabase.CreateContext())
        {
            var account = await setup.SourceAccounts.SingleAsync(stored => stored.Id == SlackAccount);
            account.ChatBacklogBoundaryUtc = Start;
            await setup.SaveChangesAsync();
        }

        _directs.Add(ConversationId(1));
        _history[ConversationId(1)] = [SlackJson.Message(After(10), Anna, "hello")];
        _clock.UtcNow = Start.AddHours(1);
        var disabling = new KnownSinceRecordingMessageRepository(new MessageRepository(_context))
        {
            BeforeTheRead = async () =>
            {
                await using var context = TestDatabase.CreateContext();
                var account = await context.SourceAccounts.SingleAsync(stored => stored.Id == SlackAccount);
                account.IsEnabled = false;
                await context.SaveChangesAsync();
            },
        };

        await RunAsync(disabling);

        disabling.BeforeTheRead.ShouldBeNull();
        _slack.Requests.ShouldBeEmpty();
        (await StoredExternalIdsAsync()).ShouldBeEmpty();
        await using var check = TestDatabase.CreateContext();
        (await check.ChatCursors.AsNoTracking().CountAsync()).ShouldBe(0);
        var after = await AccountAsync();
        after.LastSyncUtc.ShouldBeNull();
        after.LastError.ShouldBeNull();
        after.ChatBacklogBoundaryUtc.ShouldBe(Start);
        after.ChatBacklogClosedUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_message_read_in_notify_only_and_handled_after_a_switch_to_distill_is_flagged_and_gets_the_template_note()
    {
        await SaveModeAsync(SourceProcessingMode.NotifyOnly);
        _directs.Add(ConversationId(1));
        _history[ConversationId(1)] = [SlackJson.Message(After(10), Anna, "secret text 4d2e")];
        _clock.UtcNow = Start.AddHours(1);
        _onHistory = _ => SaveModeAsync(SourceProcessingMode.Distill).GetAwaiter().GetResult();

        await RunAsync();

        (await AccountAsync()).ProcessingMode.ShouldBe(SourceProcessingMode.Distill);
        await using var check = TestDatabase.CreateContext();
        var reference = await check.MessageRefs.AsNoTracking().SingleAsync();
        reference.ExcludedFromAi.ShouldBeTrue();
        var note = await check.MessageNotes.AsNoTracking().SingleAsync();
        note.WithoutAi.ShouldBeTrue();
        note.GistKind.ShouldBe(NoteGistKind.Template);
        note.Gist.ShouldNotContain("secret text 4d2e");
    }

    private static async Task SaveModeAsync(SourceProcessingMode mode)
    {
        await using var context = TestDatabase.CreateContext();
        (await new SourceAccountRepository(context).SaveProcessingModeAsync(SlackAccount, mode, false, true, CancellationToken.None))
            .ShouldBeTrue();
    }

    [Test]
    public async Task A_first_pass_that_walks_the_whole_backlog_window_closes_the_backlog_so_a_conversation_found_later_brings_no_old_message()
    {
        const int OldMessages = 5;
        _directs.Add("D0AAAA01");
        _history["D0AAAA01"] = Enumerable.Range(1, OldMessages).Select(minutes => SlackJson.Message(Before(minutes), Anna, "old")).ToList();

        await RunAsync();
        var walked = await AccountAsync();
        walked.ChatBacklogClosedUtc.ShouldBe(FirstPass);
        walked.ChatBacklogTaken.ShouldBe(OldMessages);
        _clock.UtcNow = Start.AddHours(1);
        _directs.Add("D0BBBB01");
        _history["D0BBBB01"] = [SlackJson.Message(After(10), Anna, "new"), SlackJson.Message(Before(30), Anna, "old")];
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.ShouldContain(ChatMessageId.Build("D0BBBB01", After(10)));
        stored.ShouldNotContain(ChatMessageId.Build("D0BBBB01", Before(30)));
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(OldMessages);
    }

    [Test]
    public async Task A_direct_message_sent_between_connecting_and_the_first_pass_arrives_although_other_conversations_used_the_budget()
    {
        const int Conversations = 300;
        const int MinutesBetweenOldMessages = 30;
        const int UnreachedNumber = SlackDefaults.MaxConversationCallsPerPass + 1;
        foreach (var number in Enumerable.Range(1, Conversations))
        {
            var id = ConversationId(number);
            _directs.Add(id);
            _history[id] = [SlackJson.Message(Before(number * MinutesBetweenOldMessages), Anna, $"old {number}")];
        }

        var target = ConversationId(UnreachedNumber);
        var sentAfterConnecting = SlackJson.Message(After(3), Anna, "sent before the first pass");
        _history[target].Insert(0, sentAfterConnecting);

        await RunAsync();
        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).ShouldNotContain(request => request.Form["channel"] == target);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _clock.UtcNow = FirstPass.AddHours(1);
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.ShouldContain(ChatMessageId.Build(target, After(3)));
        stored.Count(IsBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        (await AccountAsync()).ChatBacklogBoundaryUtc.ShouldBe(Start);
    }

    [Test]
    public async Task A_mention_sent_between_connecting_and_the_first_pass_arrives_although_more_than_300_older_mentions_used_the_budget()
    {
        const int OldMentions = 350;
        _mentionTs.AddRange(Enumerable.Range(1, OldMentions).Select(Before));
        _mentionTs.Add(After(3));

        await RunAsync();
        _clock.UtcNow = FirstPass.AddHours(1);
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.ShouldContain(Mention(After(3)));
        stored.Count(IsBacklog).ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_message_whose_slack_time_is_a_minute_before_connecting_arrives_as_a_later_message_when_the_budget_is_used()
    {
        const int OldMessages = 60;
        const int SecondsBeforeConnecting = 60;
        _directs.AddRange(["D0AAAA01", "D0BBBB01"]);
        _history["D0AAAA01"] = Enumerable.Range(1, OldMessages).Select(minutes => SlackJson.Message(Before(minutes), Anna, "old")).ToList();
        var justBeforeConnecting = SlackTimestamp.FromUtc(Connected.AddSeconds(-SecondsBeforeConnecting));
        _history["D0BBBB01"] = [SlackJson.Message(justBeforeConnecting, Anna, "sent as the account was connected")];
        _rateLimitedHistory.Add("D0BBBB01");

        await RunAsync();
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
        _rateLimitedHistory.Clear();
        _clock.UtcNow = FirstPass.AddHours(1);
        await RunLaterPassesAsync();

        (await StoredExternalIdsAsync()).ShouldContain(ChatMessageId.Build("D0BBBB01", justBeforeConnecting));
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(SlackDefaults.FirstRunBacklogMessages);
    }

    [Test]
    public async Task A_quiet_backlog_whose_walk_never_completes_closes_seven_days_after_the_boundary_and_a_conversation_found_later_brings_only_its_new_messages()
    {
        const int DayTheConversationIsFound = 9;
        const int DayOfItsNewMessage = 8;
        _searchRefused = true;
        _directs.Add("D0AAAA01");
        _history["D0AAAA01"] = [SlackJson.Message(Before(10), Anna, "old"), SlackJson.Message(Before(20), Anna, "older")];

        await RunAsync();
        var first = await AccountAsync();
        first.ChatBacklogClosedUtc.ShouldBeNull();
        first.ChatBacklogTaken.ShouldBe(2);
        _clock.UtcNow = Start.AddDays(SlackDefaults.BacklogOpenDays).AddSeconds(-1);
        await RunAsync();
        (await AccountAsync()).ChatBacklogClosedUtc.ShouldBeNull();
        var closing = Start.AddDays(SlackDefaults.BacklogOpenDays);
        _clock.UtcNow = closing;
        await RunAsync();
        (await AccountAsync()).ChatBacklogClosedUtc.ShouldBe(closing);

        _clock.UtcNow = Start.AddDays(DayTheConversationIsFound);
        var afterBoundary = SlackTimestamp.FromUtc(Start.AddDays(DayOfItsNewMessage));
        _directs.Add("D0BBBB01");
        _history["D0BBBB01"] = [SlackJson.Message(afterBoundary, Anna, "new"), SlackJson.Message(Before(30), Anna, "old week")];
        await RunLaterPassesAsync();

        var stored = await StoredExternalIdsAsync();
        stored.ShouldContain(ChatMessageId.Build("D0BBBB01", afterBoundary));
        stored.ShouldNotContain(ChatMessageId.Build("D0BBBB01", Before(30)));
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(2);
    }

    [Test]
    public async Task After_the_backlog_closed_by_time_the_known_ids_no_longer_reach_back_to_the_week_before_the_boundary()
    {
        _searchRefused = true;
        _directs.Add("D0AAAA01");
        _history["D0AAAA01"] = [SlackJson.Message(Before(10), Anna, "old")];
        var lookBack = TimeSpan.FromDays(SlackDefaults.InitialBackfillDays + SlackDefaults.SearchOverlapDays);
        var recording = new KnownSinceRecordingMessageRepository(new MessageRepository(_context));

        await RunAsync(recording);
        recording.KnownSince.Last().ShouldBe(Start - lookBack);
        _clock.UtcNow = Start.AddDays(SlackDefaults.BacklogOpenDays);
        await RunAsync(recording);

        recording.KnownSince.Last().ShouldBe(_clock.UtcNow - lookBack);
    }

    [Test]
    public async Task After_the_migration_a_conversation_whose_cursor_still_waits_at_the_old_first_run_start_brings_no_old_week_but_its_new_messages()
    {
        const string Conversation = "D0CONV01";
        const int OldMinutes = 3 * 24 * 60;
        const int TakenBeforeTheMigration = 3;
        var account = await _context.SourceAccounts.SingleAsync(stored => stored.Id == SlackAccount);
        account.ChatBacklogBoundaryUtc = Start;
        account.ChatBacklogClosedUtc = Start.AddDays(1);
        account.ChatBacklogTaken = TakenBeforeTheMigration;
        _context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Conversation, ConversationId = Conversation,
            ThreadTs = string.Empty, ConversationLabel = "Anna",
            LastTs = SlackTimestamp.FromUtc(Connected.AddDays(-SlackDefaults.InitialBackfillDays)),
        });
        await _context.SaveChangesAsync();
        _directs.Add(Conversation);
        _history[Conversation] = [SlackJson.Message(After(60), Anna, "since connecting"), SlackJson.Message(Before(OldMinutes), Anna, "old week")];
        _clock.UtcNow = Start.AddDays(1);

        await RunAsync();

        _slack.RequestsFor(SlackApiMethods.ConversationsHistory).Single(request => request.Form["channel"] == Conversation)
            .Form["oldest"].ShouldBe(SlackTimestamp.FromUtc(Start));
        (await StoredExternalIdsAsync()).ShouldBe([ChatMessageId.Build(Conversation, After(60))]);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(TakenBeforeTheMigration);
    }

    [Test]
    public async Task A_stored_thread_cursor_before_the_boundary_is_moved_up_to_it_when_the_backlog_closes_by_time()
    {
        const string Channel = "C0THREAD1";
        const int ParentMinutes = 120;
        const int OldReplyMinutes = 30;
        const int CursorMinutes = 60;
        const int FollowDaysLeft = 3;
        var closing = Start.AddDays(SlackDefaults.BacklogOpenDays);
        var parentTs = Before(ParentMinutes);
        var newReply = SlackTimestamp.FromUtc(closing.AddHours(-1));
        _context.ChatCursors.Add(new ChatCursor
        {
            Id = Guid.NewGuid(), SourceAccountId = SlackAccount, CursorKind = ChatCursorKind.Thread, ConversationId = Channel,
            ThreadTs = parentTs, ConversationLabel = "#general", LastTs = Before(CursorMinutes), FollowUntilUtc = closing.AddDays(FollowDaysLeft),
        });
        await _context.SaveChangesAsync();
        _replies[Channel] =
        [
            SlackJson.Message(parentTs, Self, "my question", parentTs, 2),
            SlackJson.Message(Before(OldReplyMinutes), Bob, "old reply", parentTs),
            SlackJson.Message(newReply, Bob, "new reply", parentTs),
        ];
        _clock.UtcNow = closing;

        await RunAsync();

        (await AccountAsync()).ChatBacklogClosedUtc.ShouldBe(closing);
        _slack.RequestsFor(SlackApiMethods.ConversationsReplies).Single(request => request.Form["channel"] == Channel)
            .Form["oldest"].ShouldBe(SlackTimestamp.FromUtc(Start));
        (await StoredExternalIdsAsync()).ShouldBe([ChatMessageId.Build(Channel, newReply)]);
        (await _context.ChatCursors.AsNoTracking().SingleAsync(cursor => cursor.CursorKind == ChatCursorKind.Thread)).LastTs.ShouldBe(newReply);
    }

    [Test]
    public async Task A_backlog_count_that_fails_leaves_no_reference_and_no_tracked_row_and_the_next_pass_stores_the_message_once()
    {
        const string Conversation = "D0CONV01";
        _directs.Add(Conversation);
        _history[Conversation] = [SlackJson.Message(Before(10), Anna, "old")];
        var failing = new FailingBacklogCountInterceptor();
        await _context.DisposeAsync();
        _context = new DistillDbContext(TestDatabase.CreateOptionsBuilder().AddInterceptors(failing).Options);

        await RunAsync();

        failing.Fired.ShouldBeTrue();
        (await StoredExternalIdsAsync()).ShouldBeEmpty();
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(0);
        _context.ChangeTracker.Entries<MessageRef>().ShouldBeEmpty();
        _clock.UtcNow = Start.AddHours(1);
        await RunAsync();

        (await StoredExternalIdsAsync()).ShouldBe([ChatMessageId.Build(Conversation, Before(10))]);
        (await AccountAsync()).ChatBacklogTaken.ShouldBe(1);
    }

    private FakeSlackAnswer AnswerHistory(FakeSlackRequest request)
    {
        var channel = request.Form["channel"];
        _onHistory?.Invoke(channel);
        if (_rateLimitedHistory.Contains(channel))
        {
            return FakeSlackAnswer.RateLimited(120);
        }

        var oldest = request.Form.GetValueOrDefault("oldest");
        var messages = (_history.TryGetValue(channel, out var stored) ? stored : [])
            .Where(message => SlackTimestamp.IsNewer(TsOf(message), oldest))
            .ToArray();
        return FakeSlackAnswer.Json(SlackJson.History(null, messages));
    }

    private string MentionPage(int page)
    {
        var ordered = _mentionTs.OrderBy(ts => ts, SlackTimestamp.Comparer).ToList();
        var pages = Math.Max(1, (ordered.Count + SearchPageSize - 1) / SearchPageSize);
        var matches = ordered.Skip((page - 1) * SearchPageSize).Take(SearchPageSize)
            .Select(ts => SlackJson.Match(MentionChannel, "general", ts, Bob, $"<@{Self}> look"))
            .ToArray();
        return SlackJson.Search(page, pages, matches);
    }

    private async Task RunLaterPassesAsync()
    {
        for (var pass = 0; pass < LaterPasses; pass++)
        {
            await RunAsync();
        }
    }

    private async Task RunUntilNothingNewAsync()
    {
        const int MaxPasses = 30;
        var count = (await StoredExternalIdsAsync()).Count;
        for (var pass = 0; pass < MaxPasses; pass++)
        {
            _clock.UtcNow = _clock.UtcNow.AddMinutes(FirstPassMinutesAfterConnecting);
            await RunAsync();
            var now = (await StoredExternalIdsAsync()).Count;
            if (now == count)
            {
                return;
            }

            count = now;
        }

        Assert.Fail("The passes did not settle.");
    }

    private static async Task<int> NoteCountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageNotes.AsNoTracking().CountAsync();
    }

    private Task RunAsync(IMessageRepository? messages = null) => CreatePipeline(messages).RunOnceAsync(CancellationToken.None);

    private DistillPipeline CreatePipeline(IMessageRepository? messages)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(_slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), NullLogger<SlackApiClient>.Instance);
        var reader = new SlackChatReader(client, new SlackUserNameCache(TimeProvider.System), _clock, NullLogger<SlackChatReader>.Instance);
        return new DistillPipeline(
            new SourceAccountRepository(_context), messages ?? new MessageRepository(_context), new LlmUsageRepository(_context),
            new FakeSourceReader(), reader, new ChatCursorRepository(_context), new FakeDistiller(), new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(_context), _protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                NullLogger<MailboxCredentialResolver>.Instance),
            _clock, new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 100000, StartGreetingMode.Model)),
            NullLogger<DistillPipeline>.Instance, _time);
    }

    private static async Task<List<string>> StoredExternalIdsAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.MessageRefs.AsNoTracking()
            .Where(message => message.SourceAccountId == SlackAccount)
            .Select(message => message.ExternalId)
            .ToListAsync();
    }

    private static async Task<SourceAccount> AccountAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await context.SourceAccounts.AsNoTracking().SingleAsync(account => account.Id == SlackAccount);
    }

    private static bool IsBacklog(string externalId) =>
        ChatMessageId.TryParse(externalId, out _, out var ts) && !SlackTimestamp.IsNewer(ts, SlackTimestamp.FromUtc(Start));

    private static string ConversationId(int number) => $"D0C{number:D5}";

    private static string ChannelOf(string externalId) => ChatMessageId.TryParse(externalId, out var channel, out _) ? channel : string.Empty;

    private static string TsOf(object message) => (string)((Dictionary<string, object?>)message)["ts"]!;

    private static string Mention(string ts) => ChatMessageId.Build(MentionChannel, ts);

    private static string Before(int minutes) => SlackTimestamp.FromUtc(Start.AddMinutes(-minutes));

    private static string After(int minutes) => SlackTimestamp.FromUtc(Start.AddMinutes(minutes));
}
