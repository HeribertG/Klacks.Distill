// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Distill.Api.Application.Constants;
using Klacks.Distill.Api.Application.Interfaces;
using Klacks.Distill.Api.Application.Options;
using Klacks.Distill.Api.Application.Resources;
using Klacks.Distill.Api.Application.Services;
using Klacks.Distill.Api.Domain.Enums;
using Klacks.Distill.Api.Domain.Models;
using Klacks.Distill.Api.Infrastructure.Identity;
using Klacks.Distill.Api.Infrastructure.Repositories;
using Klacks.Distill.Api.Infrastructure.Security;
using Klacks.Distill.Api.Infrastructure.Slack;
using Klacks.Distill.Tests.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Klacks.Distill.Tests.Integration;

/// <summary>
/// A Distill pass over a Slack account through the real chat reader and the fake Slack: the message text and its context reach the
/// distiller in memory, and afterwards no column of the reference, note and cursor tables and no log line of any component holds them.
/// </summary>
[TestFixture]
public class ChatPipelineTextLeakTests
{
    private const string Token = "xoxp-1111-2222-token-marker-5f6a";
    private const string TextMarker = "slack-text-marker-3e9d";
    private const string ContextMarker = "slack-context-marker-81af";
    private const string Self = "U0SELF01";
    private const string Anna = "U0ANNA01";
    private const string MalformedUser = "U0BAD-01!";
    private const string DirectChannel = "D0CONV01";
    private const string FixedTopic = "Fixed topic";
    private const string FixedGist = "Fixed gist";

    private static readonly DateTime Now = new(2026, 11, 27, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid SlackAccount = Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly string[] Tables = ["message_ref", "message_note", "chat_cursor"];

    [SetUp]
    public async Task SetUp() => await TestDatabase.ResetAsync();

    [Test]
    public async Task The_slack_text_reaches_the_distiller_in_memory_only_and_is_stored_and_logged_nowhere()
    {
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = Self,
        });
        await context.SaveChangesAsync();

        using var slack = new FakeSlackHttpHandler();
        slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im(DirectChannel, Anna)));
        slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User("Anna", "Anna Example", "anna"));
        slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies());
        slack.OnJson(
            SlackApiMethods.ConversationsHistory,
            SlackJson.History(
                null,
                SlackJson.Message(Ts(2), Anna, "please " + TextMarker),
                SlackJson.Message(Ts(3), MalformedUser, "malformed " + TextMarker),
                SlackJson.Message(Ts(5), Anna, ContextMarker)));
        var logs = new LogCapture();
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(slack, disposeHandler: false));
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(logs));
        var reader = new SlackChatReader(
            client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), new CapturingLogger<SlackChatReader>(logs));
        var distiller = new FakeDistiller
        {
            NoteFactory = _ => new DistilledNote(FixedTopic, FixedGist, null, null, 3, "Fixed reason", "en", NoteKind.Notification),
        };
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(),
            reader, new ChatCursorRepository(context), distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(context), protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                new CapturingLogger<MailboxCredentialResolver>(logs)),
            new FixedClock(Now), new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 1000, StartGreetingMode.Model)),
            new CapturingLogger<DistillPipeline>(logs));

        var result = await pipeline.RunOnceAsync(CancellationToken.None);

        result.Distilled.ShouldBe(2);
        var handed = distiller.Messages.Single(message => message.BodyText.Contains(TextMarker));
        handed.Context!.ShouldContain(line => line.Text.Contains(ContextMarker));
        await using var check = TestDatabase.CreateContext();
        (await check.MessageNotes.Select(note => note.Gist).ToListAsync()).ShouldAllBe(gist => gist == FixedGist);
        foreach (var table in Tables)
        {
            var rows = await check.Database.SqlQueryRaw<string>($"SELECT row_to_json(t)::text AS \"Value\" FROM {table} t").ToListAsync();
            rows.ShouldNotBeEmpty();
            rows.ShouldAllBe(row => !row.Contains(TextMarker) && !row.Contains(ContextMarker));
        }

        logs.Entries.ShouldContain(entry => entry.Category == typeof(SlackChatReader).FullName);
        logs.AllText.ShouldAllBe(line => !line.Contains(TextMarker) && !line.Contains(ContextMarker) && !line.Contains(Token));
    }

    [TestCase(SourceProcessingMode.NotifyOnly)]
    [TestCase(SourceProcessingMode.Distill)]
    public async Task A_bot_without_a_usable_name_leaves_its_id_only_in_the_sender_address(SourceProcessingMode mode)
    {
        const string BotUser = "U0BOTUSR";
        const string BotId = "B0CTRL01";
        var protector = new DataProtectionSecretProtector(new EphemeralDataProtectionProvider());
        await using var context = TestDatabase.CreateContext();
        context.SourceAccounts.Add(new SourceAccount
        {
            Id = SlackAccount, Kind = SourceKind.Slack, AuthKind = SourceAuthKind.SlackUserToken, DisplayName = "Slack",
            Host = "example.slack.com", UseSsl = true, UserName = "me", ProtectedSecret = protector.Protect(Token), IsEnabled = true,
            CreatedUtc = Now, ExternalTeamId = "T0TEAM01", ExternalUserId = Self, ProcessingMode = mode,
        });
        await context.SaveChangesAsync();

        using var slack = new FakeSlackHttpHandler();
        slack.OnJson(SlackApiMethods.UsersConversations, SlackJson.Conversations(null, SlackJson.Im(DirectChannel, BotUser)));
        slack.OnJson(SlackApiMethods.SearchMessages, SlackJson.Search(1, 1));
        slack.OnJson(SlackApiMethods.UsersInfo, SlackJson.User("\u0007", "\r\n", "​"));
        slack.OnJson(SlackApiMethods.ConversationsReplies, SlackJson.Replies());
        slack.OnJson(
            SlackApiMethods.ConversationsHistory,
            SlackJson.History(
                null,
                SlackJson.Message(Ts(2), null, "second alert", subtype: "bot_message", botId: BotId, botProfileName: "\u0007\r\n", username: "\t"),
                SlackJson.Message(Ts(3), null, "first alert", subtype: "bot_message", botId: BotId, botProfileName: "\u0085")));
        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(slack, disposeHandler: false));
        var logs = new LogCapture();
        var client = new SlackApiClient(factory, new ImmediateSlackRequestPacer(), new CapturingLogger<SlackApiClient>(logs));
        var reader = new SlackChatReader(
            client, new SlackUserNameCache(TimeProvider.System), new FixedClock(Now), new CapturingLogger<SlackChatReader>(logs));
        var distiller = new FakeDistiller();
        var pipeline = new DistillPipeline(
            new SourceAccountRepository(context), new MessageRepository(context), new LlmUsageRepository(context), new FakeSourceReader(),
            reader, new ChatCursorRepository(context), distiller, new FakeBulkChecker(),
            new MailboxCredentialResolver(
                new SourceAccountRepository(context), protector, Substitute.For<IMicrosoftTokenClient>(),
                new InMemoryMicrosoftAccessTokenCache(TimeProvider.System), Options.Create(new MicrosoftSignInOptions { ClientId = string.Empty }),
                new CapturingLogger<MailboxCredentialResolver>(logs)),
            new FixedClock(Now), new FakeLlmProviderFactory(),
            new FixedDistillSettingsProvider(new EffectiveDistillSettings(DistillerDefaults.DefaultNoteLanguage, 1000, StartGreetingMode.Model)),
            new CapturingLogger<DistillPipeline>(logs));

        await pipeline.RunOnceAsync(CancellationToken.None);

        await using var check = TestDatabase.CreateContext();
        var refs = await check.MessageRefs.AsNoTracking().ToListAsync();
        refs.Count.ShouldBe(2);
        refs.ShouldAllBe(message => message.SenderAddress == BotId && message.SenderName.Length == 0);
        var shown = refs.Select(message => message.Subject)
            .Concat(await check.MessageNotes.Select(note => note.Topic + " " + note.Gist + " " + note.Reason).ToListAsync())
            .Concat(await check.ChatCursors.Select(cursor => cursor.ConversationLabel).ToListAsync())
            .Concat(distiller.Messages.Select(ChatDistillerPrompt.UserText))
            .ToList();
        shown.ShouldNotBeEmpty();
        shown.ShouldAllBe(text => !text.Contains(BotId) && !text.Contains(BotUser));
        if (mode == SourceProcessingMode.Distill)
        {
            distiller.Messages.Count.ShouldBe(2);
        }
    }

    private static string Ts(int minutesAgo) => SlackTimestamp.FromUtc(Now.AddMinutes(-minutesAgo));
}
