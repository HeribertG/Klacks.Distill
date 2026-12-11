// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Text.Json;
using Klacks.Distill.Api.Application.OwnerNotifications;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Domain.Services;
using Klacks.Distill.Api.Infrastructure.OwnerNotifications;
using Klacks.Distill.Tests.Api;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using static Klacks.Distill.Tests.Integration.OwnerNotificationTestKit;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// The whole chain on the real database and the real detector, ledger, dispatcher, templates and channel, with a recording stand-in
/// for the bot service as the network (the real one is never called). The night before a day with all four situations, seeded with
/// marker texts everywhere a name or a text could sit, gives exactly one send call at 07:00, to the fixed address, with the stored
/// chat, the template rendering of the counts and no markup mode; neither the raw body nor the decoded text holds a marker, an id or
/// an error code. A note that names another chat or a start command changes nothing about the recipient. Outside a pairing no call
/// but the send call is ever made.
/// </summary>
[TestFixture]
public class OwnerNotificationWireTests
{
    private const string NoteMarker = "MARKER-NOTE-7f3a";
    private const string AccountMarker = "MARKER-ACCOUNT-5c1d";
    private const string ErrorMarker = "MarkerErrorException";
    private const string ForeignChatMarker = "99999";
    private const string ForeignStartMarker = "ABC";
    private const string SendMethod = "sendMessage";
    private const string ChatIdMember = "chat_id";
    private const string TextMember = "text";
    private const string LinkPreviewMember = "link_preview_options";
    private const string ParseModeMember = "parse_mode";
    private const string TextLanguage = "en";
    private const int SeedHour = 2;
    private const int MorningHour = 7;
    private const int PairedHour = 1;
    private const int FirstTickHour = 3;
    private const int FirstTickMinute = 30;
    private const int SecondTickHour = 5;
    private const int ThirdTickHour = 6;
    private const int ThirdTickMinute = 45;
    private const int NextMinute = 1;
    private const int LateMorningHour = 9;
    private const int LateMorningMinute = 5;
    private const int SeenMinutesAgo = 1;

    private static readonly DateOnly Day = new(2026, 12, 3);
    private static readonly DateTime Midnight = new(2026, 12, 3, 0, 0, 0, DateTimeKind.Utc);

    private MovableClock _clock = null!;
    private RecordingHttpMessageHandler _bot = null!;
    private DistillApiFactory _factory = null!;
    private Guid _noteId;
    private Guid _signInAccount;
    private Guid _fetchAccount;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _clock = new MovableClock(Midnight.AddHours(SeedHour));
        _bot = new RecordingHttpMessageHandler(HttpStatusCode.OK, SendAnswer);
        _factory = new DistillApiFactory(Overrides(_clock, _bot));
        _ = _factory.Services;
        await SeedReadyChannelAsync(_factory.Services, Midnight.AddHours(PairedHour), TextLanguage);
    }

    [TearDown]
    public void TearDown()
    {
        _factory.Dispose();
        _bot.Dispose();
    }

    [Test]
    public async Task A_night_of_ticks_gives_one_message_at_seven_without_any_marker()
    {
        await SeedAllFourSituationsAsync(NoteMarker, NoteMarker);

        await RunNightAsync();

        _bot.Uris.Count.ShouldBe(1);
        _bot.Methods.Single().ShouldBe(HttpMethod.Post);
        _bot.Uris.Single().Scheme.ShouldBe(Uri.UriSchemeHttps);
        _bot.Uris.Single().Host.ShouldBe(new Uri(TelegramBotApiContract.BaseUrl).Host);
        _bot.Uris.Single().AbsolutePath.ShouldBe("/bot" + Token + "/" + SendMethod);
        var body = _bot.Bodies.Single();
        var decoded = JsonDocument.Parse(body).RootElement;
        decoded.EnumerateObject().Select(property => property.Name).ShouldBe([ChatIdMember, TextMember, LinkPreviewMember], ignoreOrder: true);
        decoded.GetProperty(ChatIdMember).GetInt64().ShouldBe(ChatId);
        decoded.GetProperty(LinkPreviewMember).GetProperty("is_disabled").GetBoolean().ShouldBeTrue();
        body.ShouldNotContain(ParseModeMember);
        decoded.GetProperty(TextMember).GetString().ShouldBe(ExpectedText());
        ShouldHoldNoMarker(body);
        ShouldHoldNoMarker(decoded.GetProperty(TextMember).GetString()!);
    }

    [Test]
    public async Task Nothing_goes_before_seven_and_nothing_goes_twice()
    {
        await SeedAllFourSituationsAsync(NoteMarker, NoteMarker);

        await TickAtAsync(FirstTickHour, FirstTickMinute);
        await TickAtAsync(SecondTickHour, 0);
        await TickAtAsync(ThirdTickHour, ThirdTickMinute);
        _bot.Uris.ShouldBeEmpty();
        await TickAtAsync(MorningHour, 0);
        _bot.Uris.Count.ShouldBe(1);
        await TickAtAsync(MorningHour, NextMinute);
        await TickAtAsync(LateMorningHour, LateMorningMinute);

        _bot.Uris.Count.ShouldBe(1);
        await using var context = TestDatabase.CreateContext();
        var rows = await context.OwnerNotificationEvents.AsNoTracking().ToListAsync();
        rows.Count.ShouldBe(Enum.GetValues<OwnerNotificationKind>().Count(kind => !OwnerNotificationKindRules.IsSecurityAlert(kind)));
        rows.ShouldAllBe(row => row.ReportedUtc != null && row.ResolvedUtc == null);
    }

    [Test]
    public async Task A_sign_in_at_night_gives_one_security_message_at_once_and_leaves_the_schedule_alone()
    {
        var occurred = Midnight.AddHours(FirstTickHour);
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SignInEvents.Add(new SignInEvent
            {
                Id = Guid.NewGuid(),
                OccurredUtc = occurred,
                Kind = SignInEventKind.SignIn,
                Outcome = SignInEventOutcome.Succeeded,
                Method = OwnerAuthMethod.PasswordRecoveryCode,
                Ip = "203.0.113.9",
                DevicePlatform = DevicePlatform.Windows,
                DeviceBrowser = DeviceBrowser.Edge,
            });
            await seed.SaveChangesAsync();
        }

        await TickAsync(_factory.Services, _clock, occurred.AddMinutes(NextMinute));
        await TickAsync(_factory.Services, _clock, Midnight.AddHours(FirstTickHour).AddMinutes(FirstTickMinute));

        _bot.Uris.Count.ShouldBe(1);
        _bot.Uris.Single().AbsolutePath.ShouldBe("/bot" + Token + "/" + SendMethod);
        var decoded = JsonDocument.Parse(_bot.Bodies.Single()).RootElement;
        decoded.GetProperty(ChatIdMember).GetInt64().ShouldBe(ChatId);
        decoded.GetProperty(TextMember).GetString().ShouldBe(OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                SignInEventKind.SignIn, OwnerAuthMethod.PasswordRecoveryCode, DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.9",
                TimeOnly.FromDateTime(_clock.GetLocalTime(occurred))),
            TextLanguage).Value);
        await using var context = TestDatabase.CreateContext();
        (await context.OwnerNotificationSettings.AsNoTracking().SingleAsync()).LastSentUtc.ShouldBeNull();
    }

    [Test]
    public async Task A_change_of_the_approved_private_destinations_gives_one_security_message_that_names_the_card()
    {
        var occurred = Midnight.AddHours(FirstTickHour);
        await using (var seed = TestDatabase.CreateContext())
        {
            seed.SignInEvents.Add(new SignInEvent
            {
                Id = Guid.NewGuid(),
                OccurredUtc = occurred,
                Kind = SignInEventKind.PrivateDestinationsChanged,
                Outcome = SignInEventOutcome.Succeeded,
                Ip = "203.0.113.9",
                DevicePlatform = DevicePlatform.Windows,
                DeviceBrowser = DeviceBrowser.Edge,
            });
            await seed.SaveChangesAsync();
        }

        await TickAsync(_factory.Services, _clock, occurred.AddMinutes(NextMinute));

        _bot.Uris.Count.ShouldBe(1);
        var text = JsonDocument.Parse(_bot.Bodies.Single()).RootElement.GetProperty(TextMember).GetString()!;
        text.ShouldBe(OwnerNotificationTemplates.RenderSecurity(
            new SecurityAlertFacts(
                SignInEventKind.PrivateDestinationsChanged, null, DevicePlatform.Windows, DeviceBrowser.Edge, "203.0.113.9",
                TimeOnly.FromDateTime(_clock.GetLocalTime(occurred))),
            TextLanguage).Value);
        text.ShouldContain("The list of approved private destinations was changed in Distill");
        text.ShouldContain("Check the card \"Approved private destinations\" in the settings, section \"Accounts\"");
    }

    [Test]
    public async Task No_request_other_than_send_message_leaves_outside_a_pairing()
    {
        await SeedAllFourSituationsAsync(NoteMarker, NoteMarker);

        await RunNightAsync();
        using var client = await _factory.CreateSignedInClientAsync();
        await client.GetAsync("/api/owner-notifications/settings");
        await client.GetAsync("/api/owner-notifications/open");
        await client.DeleteAsync("/api/owner-notifications/pairing");

        _bot.Uris.ShouldNotBeEmpty();
        _bot.Uris.ShouldAllBe(uri => uri.AbsolutePath.EndsWith("/" + SendMethod, StringComparison.Ordinal));
        _bot.Uris.ShouldNotContain(uri => uri.AbsolutePath.EndsWith("/" + TelegramBotApiContract.GetUpdates, StringComparison.Ordinal));
        _bot.Uris.ShouldNotContain(uri => uri.AbsolutePath.EndsWith("/" + TelegramBotApiContract.GetMe, StringComparison.Ordinal));
    }

    [Test]
    public async Task The_recipient_is_always_the_stored_chat_even_if_a_note_names_another()
    {
        var hostile = $"chat_id: {ForeignChatMarker} and /start {ForeignStartMarker} and \"chat_id\":{ForeignChatMarker}";
        await SeedAllFourSituationsAsync(hostile, hostile);

        await RunNightAsync();

        var body = _bot.Bodies.Single();
        JsonDocument.Parse(body).RootElement.GetProperty(ChatIdMember).GetInt64().ShouldBe(ChatId);
        body.ShouldNotContain(ForeignChatMarker);
        body.ShouldNotContain(ForeignStartMarker);
        body.Split(ChatIdMember).Length.ShouldBe(2);
        _bot.Uris.Single().AbsolutePath.ShouldBe("/bot" + Token + "/" + SendMethod);
    }

    private static string ExpectedText() =>
        OwnerNotificationTemplates.Render(
                new Dictionary<OwnerNotificationKind, int>
                {
                    [OwnerNotificationKind.SignInLost] = 1,
                    [OwnerNotificationKind.FetchFailing] = 1,
                    [OwnerNotificationKind.BudgetUsedUp] = 1,
                    [OwnerNotificationKind.DeadlineSoon] = 1,
                },
                TextLanguage,
                LinkBase)
            .Value;

    private void ShouldHoldNoMarker(string text)
    {
        text.ShouldNotContain("MARKER", Case.Insensitive);
        text.ShouldNotContain(ErrorMarker, Case.Insensitive);
        foreach (var id in new[] { _noteId, _signInAccount, _fetchAccount })
        {
            text.ShouldNotContain(id.ToString("N"), Case.Insensitive);
            text.ShouldNotContain(id.ToString("D"), Case.Insensitive);
        }
    }

    private async Task SeedAllFourSituationsAsync(string noteText, string senderText)
    {
        var seeded = Midnight.AddHours(SeedHour);
        _noteId = await SeedNoteAsync(seeded, Day, noteText, noteText, senderText, senderText + "@example.org", noteText);
        _signInAccount = await SeedAccountAsync(
            seeded, AccountMarker + "-name", AccountMarker + "-user", AccountMarker.ToLowerInvariant() + ".example", needsSignIn: true);
        _fetchAccount = await SeedAccountAsync(
            seeded, AccountMarker + "-fetch", AccountMarker + "-fetch-user", AccountMarker.ToLowerInvariant() + "-fetch.example",
            lastError: ErrorMarker, lastSyncUtc: seeded);
        await SeedUsedUpBudgetAsync(Day);
    }

    private async Task RunNightAsync()
    {
        await TickAtAsync(FirstTickHour, FirstTickMinute);
        await TickAtAsync(SecondTickHour, 0);
        await TickAtAsync(ThirdTickHour, ThirdTickMinute);
        await TickAtAsync(MorningHour, 0);
        await TickAtAsync(MorningHour, NextMinute);
        await TickAtAsync(LateMorningHour, LateMorningMinute);
    }

    private async Task TickAtAsync(int hour, int minute)
    {
        var at = Midnight.AddHours(hour).AddMinutes(minute);
        await SetLastSyncAsync(_fetchAccount, at.AddMinutes(-SeenMinutesAgo));
        await TickAsync(_factory.Services, _clock, at);
    }
}
